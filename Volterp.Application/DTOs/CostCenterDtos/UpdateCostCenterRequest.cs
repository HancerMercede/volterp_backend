using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.CostCenterDtos;

public record UpdateCostCenterRequest(
    string Code,
    string Name,
    bool IsActive = true,
    string? Notes = null
) : IMapTo<CostCenter>
{
    /// <summary>An update carries the fields of a create: the projection lives in one place.</summary>
    public CostCenter MapTo()
        => new CreateCostCenterRequest(Code, Name, IsActive, Notes).MapTo();
}
