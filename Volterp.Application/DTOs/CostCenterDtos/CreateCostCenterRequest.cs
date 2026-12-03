using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.CostCenterDtos;

public record CreateCostCenterRequest(
    string Code,
    string Name,
    bool IsActive = true,
    string? Notes = null
) : IMapTo<CostCenter>
{
    public CostCenter MapTo()
    {
        // CompanyId is set by the service from the JWT-derived company, never from the request.
        return new CostCenter
        {
            Code = Code?.Trim() ?? string.Empty,
            Name = Name,
            IsActive = IsActive,
            Notes = Notes
        };
    }
}
