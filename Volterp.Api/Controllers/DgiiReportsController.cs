using System.Text;
using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/dgii-reports")]
[Authorize]
public class DgiiReportsController(IServiceManager serviceManager) : BaseController
{
    [HttpGet("sales-607")]
    public async Task<ActionResult<Sales607MonthDto>> GetSales607Rows(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.DgiiReports.GetSales607RowsAsync(year, month, companyId, ct);

        return result.Match<ActionResult<Sales607MonthDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            month => Ok(month));
    }

    [HttpGet("sales-607.txt")]
    public async Task<IActionResult> GetSales607Text(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.DgiiReports.GetSales607TextAsync(year, month, companyId, ct);

        return result.Match<IActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            text => File(Encoding.UTF8.GetBytes(text.Content), "text/plain; charset=utf-8", text.FileName));
    }

    [HttpGet("sales-608.txt")]
    public async Task<IActionResult> GetSales608Text(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.DgiiReports.GetSales608TextAsync(year, month, companyId, ct);

        return result.Match<IActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            text => File(Encoding.UTF8.GetBytes(text.Content), "text/plain; charset=utf-8", text.FileName));
    }

    [HttpGet("sales-606.txt")]
    public async Task<IActionResult> GetSales606Text(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.DgiiReports.GetSales606TextAsync(year, month, companyId, ct);

        return result.Match<IActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            text => File(Encoding.UTF8.GetBytes(text.Content), "text/plain; charset=utf-8", text.FileName));
    }
}
