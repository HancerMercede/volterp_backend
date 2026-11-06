using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountDtos;

public record UpdateAccountRequest(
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
        // CompanyId stays with the account the service loads, never with the request.
        return new Account
        {
            Code = Code.Trim(),
            Name = Name,
            AccountType = AccountType,
            ParentId = ParentId,
            IsPostable = IsPostable,
            IsActive = IsActive,
            Notes = Notes
        };
    }
}
