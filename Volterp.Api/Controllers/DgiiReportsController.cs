using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/dgii-reports")]
[Authorize]
public class DgiiReportsController(IServiceManager serviceManager) : BaseController
{
    [HttpGet("sales-607")]
    public async Task<ActionResult<IReadOnlyList<Sales607RowDto>>> GetSales607Rows(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.DgiiReports.GetSales607RowsAsync(year, month, companyId, ct);

        return result.Match<ActionResult<IReadOnlyList<Sales607RowDto>>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            rows => Ok(rows));
    }
}
