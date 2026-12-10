using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record UpdatePurchaseRequest(
    Guid? SupplierId,
    string? SupplierName,
    EntityStatus Status,
    decimal Total,
    string? Notes,
    List<CreatePurchaseItemRequest>? Items,
    string? Code = null,
    string? Ncf = null,
    string? ModifiedNcf = null,
    DateOnly? PaymentDate = null,
    PurchasePaymentMethod? PaymentMethod = null,
    PurchaseKind? PurchaseKind = null
) : IMapTo<Purchase>
{
    public Purchase MapTo()
        => new CreatePurchaseRequest(SupplierId, SupplierName, Status, Total, Notes, Items, Code,
            Ncf, ModifiedNcf, PaymentDate, PaymentMethod, PurchaseKind).MapTo();
}
