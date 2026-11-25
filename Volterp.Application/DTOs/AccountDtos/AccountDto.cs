using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountDtos;

public record AccountDto : IMapFrom<Account>
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public Guid? ParentId { get; set; }
    public bool IsPostable { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }

    public void MapFrom(Account source)
    {
        Id = source.Id;
        Code = source.Code;
        Name = source.Name;
        AccountType = source.AccountType;
        ParentId = source.ParentId;
        IsPostable = source.IsPostable;
        IsActive = source.IsActive;
        Notes = source.Notes;
    }
}
