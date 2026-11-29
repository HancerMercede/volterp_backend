using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.AccountingPeriodDtos;

public record CreateAccountingPeriodRequest(DateOnly From, DateOnly To) : IMapTo<AccountingPeriod>
{
    // CompanyId is set by the service from the JWT-derived company, never from the request.
    public AccountingPeriod MapTo() => new() { From = From, To = To };
}
