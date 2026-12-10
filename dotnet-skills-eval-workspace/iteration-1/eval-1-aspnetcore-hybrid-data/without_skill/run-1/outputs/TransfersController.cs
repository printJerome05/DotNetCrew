using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace InventoryApp.Features.Transfers;

[Authorize]
[Route("inventory/transfers")]
public sealed class TransfersController(
    ITransferReadRepository readRepository,
    IInventoryTransferService transferService) : Controller
{
    public const string SuccessMessageTempDataKey = "TransferSuccessMessage";

    [HttpGet("create")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var viewModel = new TransferCreateViewModel();
        await PopulateViewModelAsync(viewModel, cancellationToken);
        return View("TransferCreate", viewModel);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        TransferCreateViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateViewModelAsync(model, cancellationToken);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View("TransferCreate", model);
        }

        var request = new CreateTransferRequest
        {
            SourceWarehouseId = model.SourceWarehouseId!.Value,
            DestinationWarehouseId = model.DestinationWarehouseId!.Value,
            ProductId = model.ProductId!.Value,
            Quantity = model.Quantity!.Value,
            Notes = model.Notes
        };

        var initiatedBy = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "mvc-user";

        var result = await transferService.CreateTransferAsync(request, initiatedBy, cancellationToken);

        if (!result.IsSuccess)
        {
            var error = result.Error!;
            ModelState.AddModelError(error.TargetField ?? string.Empty, error.Detail);
            await PopulateViewModelAsync(model, cancellationToken);

            Response.StatusCode = error.Type switch
            {
                TransferErrorType.Validation => StatusCodes.Status400BadRequest,
                TransferErrorType.NotFound => StatusCodes.Status404NotFound,
                TransferErrorType.ConcurrencyConflict => StatusCodes.Status409Conflict,
                TransferErrorType.InsufficientStock => StatusCodes.Status422UnprocessableEntity,
                _ => StatusCodes.Status400BadRequest
            };

            return View("TransferCreate", model);
        }

        var summary = result.Transfer!;
        TempData[SuccessMessageTempDataKey] =
            $"Transfer {summary.ReferenceNumber} completed: moved {summary.Quantity} × {summary.ProductSku} " +
            $"from {summary.SourceWarehouseCode} to {summary.DestinationWarehouseCode}.";

        return RedirectToAction(nameof(Create));
    }

    private async Task PopulateViewModelAsync(
        TransferCreateViewModel viewModel,
        CancellationToken cancellationToken)
    {
        var lookups = await readRepository.GetFormLookupsAsync(cancellationToken);
        var recentTransfers = await readRepository.GetRecentTransfersAsync(
            take: 10,
            warehouseId: null,
            cancellationToken: cancellationToken);

        viewModel.Warehouses = lookups.Warehouses;
        viewModel.Products = lookups.Products;
        viewModel.RecentTransfers = recentTransfers;
    }
}
