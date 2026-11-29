using EitherWay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Helpers;
using Volterp.Application.DTOs.ElectronicInvoiceDtos;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SalesController(IServiceManager serviceManager) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SaleDto>>> GetAllSales(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .Sales
            .GetAllSalesAsync(pagination.PageNumber, pagination.PageSize, ct);

        return Ok(result);
    }

    [HttpGet("status/{status}")]
    public async Task<ActionResult<PagedResult<SaleDto>>> GetSalesByStatus(
        SaleStatus status,
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .Sales
            .GetSalesByStatusAsync(status, pagination.PageNumber, pagination.PageSize, ct);

        return Ok(result);
    }

    [HttpGet("pending")]
    public async Task<ActionResult<PagedResult<SaleDto>>> GetPendingSales(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .Sales
            .GetSalesByStatusAsync(SaleStatus.Pending, pagination.PageNumber, pagination.PageSize, ct);

        return Ok(result);
    }

    // Whether the taxpayer can bill right now: the path the sale takes, the
    // certificate that signs it and the room the ranges have left. The
    // seller asks it before charging, so it lives with the sales.
    [HttpGet("readiness")]
    public async Task<ActionResult<FiscalReadinessDto>> GetReadiness(CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.ElectronicInvoices.GetReadinessAsync(companyId, ct);

        return result.Match<ActionResult<FiscalReadinessDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            readiness => Ok(readiness)
        );
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<SaleDto>> GetSale(Guid id, CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.Sales.GetSaleByIdAsync(id, ct);

        return result.Match<ActionResult<SaleDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            sale => sale is null
                ? NotFound(new ErrorResponse("Not Found any sale."))
                   : Ok(sale));
    }

    [HttpPost]
    public async Task<ActionResult<SaleDto>> CreateSale([FromBody] CreateSaleRequest request, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Sales.CreateSaleAsync(request, companyId, userId, ct);
        return result.Match<ActionResult<SaleDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            sale => CreatedAtAction(nameof(GetSale), new { id = sale.Id }, sale)
        );
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<SaleDto>> UpdateSale(Guid id, [FromBody] UpdateSaleRequest request, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Sales.UpdateSaleAsync(id, companyId, request, userId, ct);
        return result.Match<ActionResult<SaleDto>>(
            error => error.Kind == ErrorKind.NotFound
                ? NotFound(new ErrorResponse(error.Message))
                : BadRequest(new ErrorResponse(error.Message)),
            sale => Ok(sale)
        );
    }

    [HttpPut("{id}/complete")]
    public async Task<ActionResult<SaleDto>> CompleteSale(
        Guid id,
        [FromBody] CompleteSaleRequest? request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Sales.CompleteSaleAsync(
            id, companyId, userId, request?.AsCommercialInvoice ?? false, ct);
        return result.Match<ActionResult<SaleDto>>(
            error => error.Kind == ErrorKind.NotFound
                ? NotFound(new ErrorResponse(error.Message))
                : BadRequest(new ErrorResponse(error.Message)),
            sale => Ok(sale)
        );
    }

    // The cashier closes the sale: it stays on record as cancelled and the
    // stock it reserved comes back.
    [HttpPut("{id}/cancel")]
    public async Task<ActionResult<SaleDto>> CancelSale(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Sales.CancelSaleAsync(id, companyId, userId, ct);
        return result.Match<ActionResult<SaleDto>>(
            error => error.Kind == ErrorKind.NotFound
                ? NotFound(new ErrorResponse(error.Message))
                : BadRequest(new ErrorResponse(error.Message)),
            sale => Ok(sale)
        );
    }

    [HttpPut("{id}/void")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<SaleDto>> VoidSale(Guid id, [FromBody] VoidSaleRequest request, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Sales.VoidSaleAsync(id, companyId, request, userId, ct);
        return result.Match<ActionResult<SaleDto>>(
            error => NotFound(new ErrorResponse(error.Message)),
            sale => Ok(sale)
        );
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult> DeleteSale(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.Sales.DeleteSaleAsync(id, companyId, ct);
        return result.Match<ActionResult>(
            error => error.Kind == ErrorKind.NotFound
                ? NotFound(new ErrorResponse(error.Message))
                : BadRequest(new ErrorResponse(error.Message)),
            _ => NoContent()
        );
    }
}