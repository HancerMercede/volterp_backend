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
    /// <summary>An update carries the chart fields of a create: the projection lives in one place.</summary>
    public Account MapTo()
        => new CreateAccountRequest(Code, Name, AccountType, ParentId, IsPostable, IsActive, Notes).MapTo();
}
