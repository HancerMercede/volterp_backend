using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountDtos;

public record CreateAccountRequest(
    string Code,
    string Name,
    AccountType AccountType,
    Guid? ParentId = null,
    bool IsPostable = true,
    bool IsActive = true,
    string? Notes = null
) : IMapTo<Account>
{
    public Account MapTo()
    {
        // CompanyId is set by the service from the JWT-derived company, never from the request.
        return new Account
        {
            Code = Code?.Trim() ?? string.Empty,
            Name = Name,
            AccountType = AccountType,
            ParentId = ParentId,
            IsPostable = IsPostable,
            IsActive = IsActive,
            Notes = Notes
        };
    }
}
