using Volterp.Api.Authorization;
using Volterp.Application.DTOs.CostCenterDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/cost-centers")]
[Authorize]
public class CostCentersController(IServiceManager serviceManager) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CostCenterDto>>> GetAllCostCenters(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .CostCenters
            .GetAllAsync(pagination.PageNumber, pagination.PageSize, GetCurrentUserCompanyId(), ct);

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CostCenterDto>> GetCostCenter(Guid id, CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.CostCenters.GetByIdAsync(id, GetCurrentUserCompanyId(), ct);

        return result.Match<ActionResult<CostCenterDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            costCenter => costCenter is null
                ? NotFound(new ErrorResponse(Volterp.Application.Helpers.Constants.CostCenterNotFoundMessage))
                : Ok(costCenter));
    }

    [HttpPost]
    [Authorize(Policy = PermissionPolicies.AccountingWrite, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CostCenterDto>> CreateCostCenter([FromBody] CreateCostCenterRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.CostCenters.CreateAsync(request, companyId, userId, ct);

        return result.Match<ActionResult<CostCenterDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            costCenter => CreatedAtAction(nameof(GetCostCenter), new { id = costCenter.Id }, costCenter));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = PermissionPolicies.AccountingWrite, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CostCenterDto>> UpdateCostCenter(Guid id,
        [FromBody] UpdateCostCenterRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.CostCenters.UpdateAsync(id, request, companyId, userId, ct);

        return result.Match<ActionResult<CostCenterDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            costCenter => Ok(costCenter));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = PermissionPolicies.AccountingDelete, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult> DeleteCostCenter(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.CostCenters.DeleteAsync(id, companyId, ct);

        return result.Match<ActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            _ => NoContent());
    }
}
