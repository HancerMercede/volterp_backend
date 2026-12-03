using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.CostCenterDtos;

public record CostCenterDto : IMapFrom<CostCenter>
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string? Notes { get; set; }

    public void MapFrom(CostCenter source)
    {
        Id = source.Id;
        Code = source.Code;
        Name = source.Name;
        IsActive = source.IsActive;
        Notes = source.Notes;
    }
}
