using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace DotNetCrew.Core;

/// <summary>
/// Provider-agnostic IChatClient targeting any OpenAI-compatible /chat/completions endpoint:
/// local offline Ollama (http://localhost:11434/v1), LM Studio (http://localhost:1234/v1),
/// llama.cpp, vLLM, GitHub Models, OpenRouter, or OpenAI. Zero external SDK bloat.
/// </summary>
public sealed class OpenAiCompatibleChatClient : IChatClient
{
    private static readonly HttpClient SharedHttp = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    });

    private readonly HttpClient _http;
    private readonly string _endpoint;
    private readonly string _model;
    private readonly string? _apiKey;
    private readonly TimeSpan _timeout;

    public OpenAiCompatibleChatClient(BotOptions options, HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _endpoint = options.Endpoint.TrimEnd('/');
        _model = options.Model;
        _apiKey = options.ApiKey;
        _timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 10, 600));
        _http = httpClient ?? SharedHttp;
    }

    public ChatClientMetadata Metadata => new("DotNetCrew.OpenAiCompatible", new Uri(_endpoint), _model);

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var payload = BuildRequestJson(messages, options);
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_endpoint}/chat/completions")
        {
            Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);

        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                $"Could not reach LLM endpoint '{_endpoint}'. If using free offline Ollama, start it (`ollama serve`) and pull a model (`ollama pull {_model}`). Details: {ex.Message}",
                ex);
        }

        using (resp)
        {
            var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"LLM endpoint returned HTTP {(int)resp.StatusCode}: {body}");
            }

            return ParseResponse(body);
        }
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        foreach (var msg in response.Messages)
        {
            yield return new ChatResponseUpdate(msg.Role, msg.Text);
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
        // SharedHttp is process-pooled; injected HttpClient lifetimes remain owned by the caller.
    }

    private JsonObject BuildRequestJson(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var msgArray = new JsonArray();
        foreach (var m in messages)
        {
            var role = m.Role == ChatRole.System ? "system"
                : m.Role == ChatRole.Assistant ? "assistant"
                : m.Role == ChatRole.Tool ? "tool"
                : "user";

            var toolCalls = m.Contents.OfType<FunctionCallContent>().ToList();
            var toolResults = m.Contents.OfType<FunctionResultContent>().ToList();

            if (toolResults.Count > 0)
            {
                foreach (var tr in toolResults)
                {
                    msgArray.Add(new JsonObject
                    {
                        ["role"] = "tool",
                        ["tool_call_id"] = tr.CallId,
                        ["content"] = tr.Result?.ToString() ?? string.Empty
                    });
                }
                continue;
            }

            var node = new JsonObject
            {
                ["role"] = role,
                ["content"] = m.Text ?? string.Empty
            };

            if (toolCalls.Count > 0)
            {
                var tcArr = new JsonArray();
                foreach (var tc in toolCalls)
                {
                    tcArr.Add(new JsonObject
                    {
                        ["id"] = tc.CallId,
                        ["type"] = "function",
                        ["function"] = new JsonObject
                        {
                            ["name"] = tc.Name,
                            ["arguments"] = JsonSerializer.Serialize(tc.Arguments ?? new Dictionary<string, object?>())
                        }
                    });
                }
                node["tool_calls"] = tcArr;
            }

            msgArray.Add(node);
        }

        var root = new JsonObject
        {
            ["model"] = options?.ModelId ?? _model,
            ["messages"] = msgArray,
            ["temperature"] = options?.Temperature ?? 0.2f
        };

        if (options?.Tools is { Count: > 0 } tools)
        {
            var toolsArr = new JsonArray();
            foreach (var tool in tools.OfType<AIFunction>())
            {
                var schemaNode = JsonNode.Parse(tool.JsonSchema.GetRawText()) ?? new JsonObject { ["type"] = "object" };
                toolsArr.Add(new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    {
                        ["name"] = tool.Name,
                        ["description"] = tool.Description,
                        ["parameters"] = schemaNode
                    }
                });
            }
            if (toolsArr.Count > 0)
            {
                root["tools"] = toolsArr;
            }
        }

        return root;
    }

    private static ChatResponse ParseResponse(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var choice = root.GetProperty("choices")[0];
        var messageEl = choice.GetProperty("message");

        var contents = new List<AIContent>();
        if (messageEl.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.String)
        {
            var text = contentEl.GetString();
            if (!string.IsNullOrEmpty(text))
            {
                contents.Add(new TextContent(text));
            }
        }

        if (messageEl.TryGetProperty("tool_calls", out var tcEl) && tcEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var tc in tcEl.EnumerateArray())
            {
                var callId = tc.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? Guid.NewGuid().ToString("N") : Guid.NewGuid().ToString("N");
                var fn = tc.GetProperty("function");
                var fnName = fn.GetProperty("name").GetString() ?? string.Empty;
                var argDict = new Dictionary<string, object?>();
                if (fn.TryGetProperty("arguments", out var argsEl))
                {
                    var rawArgs = argsEl.ValueKind == JsonValueKind.String ? argsEl.GetString() : argsEl.GetRawText();
                    if (!string.IsNullOrWhiteSpace(rawArgs))
                    {
                        try
                        {
                            var parsed = JsonSerializer.Deserialize<Dictionary<string, object?>>(rawArgs);
                            if (parsed is not null) argDict = parsed;
                        }
                        catch (JsonException)
                        {
                            // Keep empty argument dictionary if model emitted malformed JSON arguments
                        }
                    }
                }
                contents.Add(new FunctionCallContent(callId, fnName, argDict));
            }
        }

        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, contents));
        if (root.TryGetProperty("usage", out var usageEl))
        {
            var inputTokens = usageEl.TryGetProperty("prompt_tokens", out var pt) ? pt.GetInt64() : 0;
            var outputTokens = usageEl.TryGetProperty("completion_tokens", out var ct) ? ct.GetInt64() : 0;
            response.Usage = new UsageDetails
            {
                InputTokenCount = inputTokens,
                OutputTokenCount = outputTokens,
                TotalTokenCount = inputTokens + outputTokens
            };
        }
        return response;
    }
}
