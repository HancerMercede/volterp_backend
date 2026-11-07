using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record CreatePurchaseRequest(
    Guid? SupplierId,
    string? SupplierName,
    EntityStatus Status,
    decimal Total,
    string? Notes,
    List<CreatePurchaseItemRequest>? Items,
    string? Code = null
) : IMapTo<Purchase>
{
    public Purchase MapTo() => new Purchase
    {
        // CompanyId is set by the service from the tenant in the token.
        Code = Code ?? string.Empty,
        SupplierId = SupplierId,
        SupplierName = SupplierName ?? string.Empty,
        Status = Status,
        Total = Total,
        Notes = Notes ?? string.Empty,
        Items = Items?.Map(i => i.Project()) ?? []
    };
}
