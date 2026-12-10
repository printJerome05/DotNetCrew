using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryApp.Features.Transfers;

public static class TransferEndpoints
{
    public const string GetByIdEndpointName = "GetInventoryTransferById";
    private const string ProblemTypeBaseUri = "https://api.inventory.example.com/problems/";

    public static IServiceCollection AddInventoryTransferFeature(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITransferReadRepository, TransferReadRepository>();
        services.AddScoped<IInventoryTransferService, InventoryTransferService>();

        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
                context.ProblemDetails.Extensions["traceId"] =
                    Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
            };
        });

        return services;
    }

    public static RouteGroupBuilder MapTransferEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/v1/inventory/transfers")
            .WithTags("Inventory Transfers")
            .RequireAuthorization();

        group.MapGet("/", GetRecentTransfersAsync)
            .WithName("GetRecentInventoryTransfers")
            .WithSummary("List recent inventory transfers")
            .Produces<IReadOnlyList<TransferSummaryDto>>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/{id:guid}", GetTransferByIdAsync)
            .WithName(GetByIdEndpointName)
            .WithSummary("Get an inventory transfer summary by identifier")
            .Produces<TransferSummaryDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateTransferAsync)
            .WithName("CreateInventoryTransfer")
            .WithSummary("Transfer inventory stock between two warehouses")
            .Produces<TransferSummaryDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    private static async Task<Results<Ok<IReadOnlyList<TransferSummaryDto>>, ValidationProblem>> GetRecentTransfersAsync(
        [FromQuery] int? take,
        [FromQuery] Guid? warehouseId,
        ITransferReadRepository readRepository,
        CancellationToken cancellationToken)
    {
        var effectiveTake = take ?? 20;
        if (effectiveTake is < 1 or > 100)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["take"] = ["Parameter 'take' must be between 1 and 100."]
                },
                title: "Invalid query parameter",
                type: $"{ProblemTypeBaseUri}validation-error");
        }

        var transfers = await readRepository.GetRecentTransfersAsync(
            effectiveTake,
            warehouseId,
            cancellationToken);

        return TypedResults.Ok(transfers);
    }

    private static async Task<Results<Ok<TransferSummaryDto>, ProblemHttpResult>> GetTransferByIdAsync(
        Guid id,
        ITransferReadRepository readRepository,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var transfer = await readRepository.GetTransferSummaryByIdAsync(id, cancellationToken);
        if (transfer is null)
        {
            return TypedResults.Problem(
                type: $"{ProblemTypeBaseUri}resource-not-found",
                title: "Inventory transfer not found",
                detail: $"No inventory transfer exists with identifier '{id}'.",
                statusCode: StatusCodes.Status404NotFound,
                instance: httpContext.Request.Path,
                extensions: new Dictionary<string, object?>
                {
                    ["transferId"] = id
                });
        }

        return TypedResults.Ok(transfer);
    }

    private static async Task<Results<CreatedAtRoute<TransferSummaryDto>, ValidationProblem, ProblemHttpResult>> CreateTransferAsync(
        CreateTransferRequest request,
        IInventoryTransferService transferService,
        ClaimsPrincipal user,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validationErrors = ValidateRequest(request);
        if (validationErrors.Count > 0)
        {
            return TypedResults.ValidationProblem(
                validationErrors,
                title: "One or more validation errors occurred.",
                type: $"{ProblemTypeBaseUri}validation-error",
                instance: httpContext.Request.Path);
        }

        var initiatedBy = user.FindFirstValue(ClaimTypes.Name)
            ?? user.FindFirstValue(ClaimTypes.Email)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "api-user";

        var result = await transferService.CreateTransferAsync(request, initiatedBy, cancellationToken);
        if (result.IsSuccess)
        {
            return TypedResults.CreatedAtRoute(
                value: result.Transfer!,
                routeName: GetByIdEndpointName,
                routeValues: new { id = result.Transfer!.Id });
        }

        return MapErrorToProblemResult(result.Error!, httpContext);
    }

    private static ProblemHttpResult MapErrorToProblemResult(TransferError error, HttpContext httpContext)
    {
        var statusCode = error.Type switch
        {
            TransferErrorType.Validation => StatusCodes.Status400BadRequest,
            TransferErrorType.NotFound => StatusCodes.Status404NotFound,
            TransferErrorType.ConcurrencyConflict => StatusCodes.Status409Conflict,
            TransferErrorType.InsufficientStock => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status500InternalServerError
        };

        var extensions = new Dictionary<string, object?>
        {
            ["errorCode"] = error.Code
        };

        if (!string.IsNullOrWhiteSpace(error.TargetField))
        {
            extensions["field"] = error.TargetField;
        }

        if (error.Extensions is not null)
        {
            foreach (var (key, value) in error.Extensions)
            {
                extensions[key] = value;
            }
        }

        return TypedResults.Problem(
            type: $"{ProblemTypeBaseUri}{error.Code.Replace('_', '-')}",
            title: error.Title,
            detail: error.Detail,
            statusCode: statusCode,
            instance: httpContext.Request.Path,
            extensions: extensions);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateTransferRequest request)
    {
        var validationResults = new List<ValidationResult>();
        var context = new ValidationContext(request);
        Validator.TryValidateObject(request, context, validationResults, validateAllProperties: true);

        return validationResults
            .SelectMany(result =>
            {
                var members = result.MemberNames.Any() ? result.MemberNames : [string.Empty];
                return members.Select(member => (Member: member, Message: result.ErrorMessage ?? "Invalid value."));
            })
            .GroupBy(item => item.Member, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.Message).Distinct().ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }
}
