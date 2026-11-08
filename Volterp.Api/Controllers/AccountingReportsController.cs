using Volterp.Application.DTOs.AccountingReportDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/accounting-reports")]
[Authorize]
public class AccountingReportsController(IServiceManager serviceManager) : BaseController
{
    [HttpGet("balance")]
    public async Task<ActionResult<BalanceDto>> GetBalance(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.AccountingReports.GetBalanceAsync(from, to, companyId, ct);

        return result.Match<ActionResult<BalanceDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            balance => Ok(balance));
    }
}
