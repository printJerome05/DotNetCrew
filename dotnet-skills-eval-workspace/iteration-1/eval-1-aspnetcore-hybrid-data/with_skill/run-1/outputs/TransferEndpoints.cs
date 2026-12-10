using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InventoryApp.Features.Transfers;

/// <summary>
/// Registers RFC 9457 ProblemDetails and domain exception translation for Inventory Transfers.
/// </summary>
public static class TransferProblemDetailsExtensions
{
    public static IServiceCollection AddTransferProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance =
                    $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
                context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
            };
        });

        services.AddExceptionHandler<TransferDomainExceptionHandler>();
        return services;
    }
}

/// <summary>
/// Maps domain and concurrency faults deterministically to RFC 9457 ProblemDetails
/// without leaking internal exception stack traces in production.
/// </summary>
public sealed class TransferDomainExceptionHandler(
    ILogger<TransferDomainExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, errorType) = exception switch
        {
            TransferNotFoundException => (
                StatusCodes.Status404NotFound,
                "Transfer resource not found",
                "https://inventory.example.com/problems/transfer-not-found"),
            ConcurrencyConflictException or DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Inventory concurrency conflict",
                "https://inventory.example.com/problems/concurrency-conflict"),
            InsufficientStockException => (
                StatusCodes.Status422UnprocessableEntity,
                "Insufficient available inventory",
                "https://inventory.example.com/problems/insufficient-stock"),
            DomainRuleViolationException => (
                StatusCodes.Status422UnprocessableEntity,
                "Transfer business rule violation",
                "https://inventory.example.com/problems/business-rule-violation"),
            _ => (0, string.Empty, string.Empty)
        };

        if (statusCode == 0)
        {
            logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
            return false;
        }

        logger.LogWarning(
            exception,
            "Domain fault ({StatusCode}) on {Method} {Path}: {Message}",
            statusCode,
            httpContext.Request.Method,
            httpContext.Request.Path,
            exception.Message);

        httpContext.Response.StatusCode = statusCode;

        var detail = exception is DbUpdateConcurrencyException
            ? "Stock levels changed concurrently while processing your transfer. Refresh balances and retry."
            : exception.Message;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Type = errorType,
                Title = title,
                Status = statusCode,
                Detail = detail
            }
        });
    }
}

/// <summary>
/// ASP.NET Core 9 Minimal API route group for Inventory Transfer operations.
/// </summary>
public static class TransferEndpoints
{
    public const string ReadWritePolicy = "InventoryTransfersReadWrite";
    public const string RateLimitPolicy = "ApiPerTenant";

    public static RouteGroupBuilder MapTransferEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/transfers")
            .WithTags("Inventory Transfers")
            .RequireAuthorization(ReadWritePolicy)
            .RequireRateLimiting(RateLimitPolicy);

        group.MapPost("/", CreateTransferAsync)
            .WithName("CreateInventoryTransfer")
            .WithSummary("Execute an atomic inventory transfer between two warehouses.")
            .Produces<TransferReceiptDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{transferId:guid}", GetTransferByIdAsync)
            .WithName("GetInventoryTransferById")
            .WithSummary("Fetch a single inventory transfer detail projection scoped to the caller's tenant.")
            .Produces<TransferDetailDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", ListTransfersAsync)
            .WithName("ListInventoryTransfers")
            .WithSummary("Query paginated inventory transfers for the caller's tenant.")
            .Produces<PagedResult<TransferSummaryDto>>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    public static async Task<Results<Created<TransferReceiptDto>, ValidationProblem, ForbidHttpResult>> CreateTransferAsync(
        CreateTransferRequest request,
        ClaimsPrincipal user,
        IInventoryTransferService transferService,
        CancellationToken ct)
    {
        if (!TryExtractTenantContext(user, out var tenantId, out var userId))
        {
            return TypedResults.Forbid();
        }

        var validationErrors = ValidateCreateRequest(request);
        if (validationErrors.Count > 0)
        {
            return TypedResults.ValidationProblem(
                validationErrors,
                title: "One or more inventory transfer validation errors occurred.",
                type: "https://inventory.example.com/problems/validation-error");
        }

        var receipt = await transferService.ExecuteTransferAsync(tenantId, userId, request, ct);
        return TypedResults.Created($"/api/v1/transfers/{receipt.TransferId}", receipt);
    }

    public static async Task<Results<Ok<TransferDetailDto>, NotFound<ProblemDetails>, ForbidHttpResult>> GetTransferByIdAsync(
        Guid transferId,
        ClaimsPrincipal user,
        ITransferReadRepository readRepository,
        CancellationToken ct)
    {
        if (!TryExtractTenantContext(user, out var tenantId, out _))
        {
            return TypedResults.Forbid();
        }

        var detail = await readRepository.GetTransferDetailAsync(tenantId, transferId, ct);
        if (detail is null)
        {
            return TypedResults.NotFound(new ProblemDetails
            {
                Type = "https://inventory.example.com/problems/transfer-not-found",
                Title = "Transfer not found",
                Status = StatusCodes.Status404NotFound,
                Detail = $"Inventory transfer '{transferId}' was not found for this tenant."
            });
        }

        return TypedResults.Ok(detail);
    }

    public static async Task<Results<Ok<PagedResult<TransferSummaryDto>>, ValidationProblem, ForbidHttpResult>> ListTransfersAsync(
        [AsParameters] TransferListQuery query,
        ClaimsPrincipal user,
        ITransferReadRepository readRepository,
        CancellationToken ct)
    {
        if (!TryExtractTenantContext(user, out var tenantId, out _))
        {
            return TypedResults.Forbid();
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.Page < 1)
        {
            errors[nameof(query.Page)] = ["Page must be at least 1."];
        }

        if (query.PageSize is < 1 or > 100)
        {
            errors[nameof(query.PageSize)] = ["PageSize must be between 1 and 100."];
        }

        if (query.Sku is { Length: > 64 })
        {
            errors[nameof(query.Sku)] = ["SKU filter cannot exceed 64 characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var page = await readRepository.GetPagedTransfersAsync(
            tenantId,
            query.Sku,
            query.WarehouseId,
            query.Page,
            query.PageSize,
            ct);

        return TypedResults.Ok(page);
    }

    internal static Dictionary<string, string[]> ValidateCreateRequest(CreateTransferRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(request.Sku))
        {
            errors[nameof(request.Sku)] = ["SKU is required."];
        }
        else if (request.Sku.Trim().Length > 64)
        {
            errors[nameof(request.Sku)] = ["SKU must be 64 characters or fewer."];
        }

        if (request.SourceWarehouseId == Guid.Empty)
        {
            errors[nameof(request.SourceWarehouseId)] = ["Select a valid source warehouse."];
        }

        if (request.DestinationWarehouseId == Guid.Empty)
        {
            errors[nameof(request.DestinationWarehouseId)] = ["Select a valid destination warehouse."];
        }

        if (request.SourceWarehouseId != Guid.Empty &&
            request.SourceWarehouseId == request.DestinationWarehouseId)
        {
            errors[nameof(request.DestinationWarehouseId)] =
                ["Destination warehouse must be different from the source warehouse."];
        }

        if (request.Quantity <= 0m || request.Quantity > 1_000_000m)
        {
            errors[nameof(request.Quantity)] = ["Quantity must be greater than 0 and at most 1,000,000."];
        }

        if (request.ReferenceNote is { Length: > 250 })
        {
            errors[nameof(request.ReferenceNote)] = ["Reference note cannot exceed 250 characters."];
        }

        return errors;
    }

    internal static bool TryExtractTenantContext(
        ClaimsPrincipal user,
        out Guid tenantId,
        out string userId)
    {
        tenantId = Guid.Empty;
        userId = string.Empty;

        var tenantClaim = user.FindFirstValue("tenant_id");
        var subjectClaim = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");

        if (!Guid.TryParse(tenantClaim, out tenantId) || string.IsNullOrWhiteSpace(subjectClaim))
        {
            return false;
        }

        userId = subjectClaim;
        return true;
    }
}

/// <summary>
/// MVC Controller serving the TransferCreate.cshtml Razor screen with PRG,
/// ViewModel-only binding, dropdown repopulation on validation failure, and CSRF protection.
/// </summary>
[Authorize(Policy = TransferEndpoints.ReadWritePolicy)]
[Route("transfers")]
public sealed class TransfersController(
    IInventoryTransferService transferService,
    ITransferReadRepository readRepository) : Controller
{
    [HttpGet("create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (!TransferEndpoints.TryExtractTenantContext(User, out var tenantId, out _))
        {
            return Forbid();
        }

        var vm = await BuildCreateViewModelAsync(tenantId, new TransferCreateInput(), ct);
        return View("TransferCreate", vm);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TransferCreateInput input, CancellationToken ct)
    {
        if (!TransferEndpoints.TryExtractTenantContext(User, out var tenantId, out var userId))
        {
            return Forbid();
        }

        if (input.SourceWarehouseId.HasValue &&
            input.DestinationWarehouseId.HasValue &&
            input.SourceWarehouseId.Value == input.DestinationWarehouseId.Value)
        {
            ModelState.AddModelError(
                nameof(TransferCreateViewModel.Input) + "." + nameof(TransferCreateInput.DestinationWarehouseId),
                "Destination warehouse must differ from source warehouse.");
        }

        if (!ModelState.IsValid)
        {
            var invalidVm = await BuildCreateViewModelAsync(tenantId, input, ct);
            return View("TransferCreate", invalidVm);
        }

        var request = new CreateTransferRequest(
            Sku: input.Sku.Trim(),
            SourceWarehouseId: input.SourceWarehouseId!.Value,
            DestinationWarehouseId: input.DestinationWarehouseId!.Value,
            Quantity: input.Quantity!.Value,
            ReferenceNote: string.IsNullOrWhiteSpace(input.ReferenceNote) ? null : input.ReferenceNote.Trim(),
            IdempotencyKey: input.IdempotencyKey);

        try
        {
            var receipt = await transferService.ExecuteTransferAsync(tenantId, userId, request, ct);
            TempData["StatusMessage"] =
                $"Transfer {receipt.TransferNumber} completed: moved {receipt.Quantity:N4} units of {receipt.Sku} " +
                $"from {receipt.SourceWarehouseName} to {receipt.DestinationWarehouseName}.";

            // Post-Redirect-Get (PRG) prevents duplicate submissions on browser refresh.
            return RedirectToAction(nameof(Create));
        }
        catch (InsufficientStockException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (ConcurrencyConflictException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (DomainRuleViolationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (TransferNotFoundException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        var retryVm = await BuildCreateViewModelAsync(tenantId, input, ct);
        return View("TransferCreate", retryVm);
    }

    private async Task<TransferCreateViewModel> BuildCreateViewModelAsync(
        Guid tenantId,
        TransferCreateInput input,
        CancellationToken ct)
    {
        var warehouses = await readRepository.GetActiveWarehousesAsync(tenantId, ct);
        var recentPage = await readRepository.GetPagedTransfersAsync(
            tenantId,
            skuFilter: null,
            warehouseId: null,
            page: 1,
            pageSize: 10,
            ct);

        var warehouseOptions = warehouses
            .Select(w => new SelectListItem
            {
                Value = w.WarehouseId.ToString(),
                Text = $"{w.Code} — {w.Name}"
            })
            .ToList();

        return new TransferCreateViewModel
        {
            Input = input,
            Warehouses = warehouseOptions,
            RecentTransfers = recentPage.Items,
            TotalTransferCount = recentPage.TotalCount
        };
    }
}

// -----------------------------------------------------------------------------
// Explicit Immutable API DTOs & MVC ViewModels (Never expose EF Core entities)
// -----------------------------------------------------------------------------

public sealed record CreateTransferRequest(
    string Sku,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string? ReferenceNote,
    Guid? IdempotencyKey = null);

public sealed record TransferListQuery(
    string? Sku = null,
    Guid? WarehouseId = null,
    int Page = 1,
    int PageSize = 25);

public sealed record TransferReceiptDto(
    Guid TransferId,
    string TransferNumber,
    string Sku,
    Guid SourceWarehouseId,
    string SourceWarehouseName,
    decimal SourceRemainingOnHand,
    Guid DestinationWarehouseId,
    string DestinationWarehouseName,
    decimal DestinationUpdatedOnHand,
    decimal Quantity,
    string? ReferenceNote,
    string CreatedByUserId,
    DateTimeOffset CreatedAtUtc);

public sealed record TransferDetailDto(
    Guid TransferId,
    string TransferNumber,
    string Sku,
    Guid SourceWarehouseId,
    string SourceWarehouseCode,
    string SourceWarehouseName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseCode,
    string DestinationWarehouseName,
    decimal Quantity,
    string? ReferenceNote,
    string CreatedByUserId,
    DateTimeOffset CreatedAtUtc);

public sealed record TransferSummaryDto(
    Guid TransferId,
    string TransferNumber,
    string Sku,
    string SourceWarehouseCode,
    string DestinationWarehouseCode,
    decimal Quantity,
    DateTimeOffset CreatedAtUtc);

public sealed record WarehouseOptionDto(
    Guid WarehouseId,
    string Code,
    string Name);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class TransferCreateViewModel
{
    public required TransferCreateInput Input { get; init; }
    public required IReadOnlyList<SelectListItem> Warehouses { get; init; }
    public required IReadOnlyList<TransferSummaryDto> RecentTransfers { get; init; }
    public required int TotalTransferCount { get; init; }
}

public sealed class TransferCreateInput
{
    [HiddenInput]
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Enter the item SKU to transfer.")]
    [StringLength(64, ErrorMessage = "SKU must be 64 characters or fewer.")]
    [Display(Name = "Item SKU")]
    public string Sku { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select a source warehouse.")]
    [Display(Name = "Source Warehouse")]
    public Guid? SourceWarehouseId { get; set; }

    [Required(ErrorMessage = "Select a destination warehouse.")]
    [Display(Name = "Destination Warehouse")]
    public Guid? DestinationWarehouseId { get; set; }

    [Required(ErrorMessage = "Enter the transfer quantity.")]
    [Range(typeof(decimal), "0.0001", "1000000.0000", ErrorMessage = "Quantity must be between 0.0001 and 1,000,000.")]
    [Display(Name = "Transfer Quantity")]
    public decimal? Quantity { get; set; }

    [StringLength(250, ErrorMessage = "Reference note cannot exceed 250 characters.")]
    [Display(Name = "Reference Note (Optional)")]
    public string? ReferenceNote { get; set; }
}
