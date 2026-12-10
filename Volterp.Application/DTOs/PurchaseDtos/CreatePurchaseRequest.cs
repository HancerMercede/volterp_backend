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
    string? Code = null,
    string? Ncf = null,
    string? ModifiedNcf = null,
    DateOnly? PaymentDate = null,
    PurchasePaymentMethod? PaymentMethod = null,
    PurchaseKind? PurchaseKind = null
) : IMapTo<Purchase>
{
    public Purchase MapTo()
    {
        var purchase = new Purchase
        {
            // CompanyId is set by the service from the tenant in the token.
            Code = Code ?? string.Empty,
            SupplierId = SupplierId,
            SupplierName = SupplierName ?? string.Empty,
            Status = Status,
            Total = Total,
            Notes = Notes ?? string.Empty,
            // The fiscal document of the purchase and the one a note modifies.
            Ncf = Ncf?.Trim(),
            ModifiedNcf = ModifiedNcf?.Trim(),
            // The day the document was paid: it is empty when the document was
            // not paid, because the format leaves that column blank.
            PaymentDate = PaymentDate,
            Items = Items?.Map(i => i.Project()) ?? []
        };

        // The form of payment and the kind of goods and services bought are
        // facts of the document: a request that brings them sets them, a
        // request that does not leaves the defaults of the entity.
        if (PaymentMethod.HasValue)
            purchase.PaymentMethod = PaymentMethod.Value;

        if (PurchaseKind.HasValue)
            purchase.PurchaseKind = PurchaseKind.Value;

        return purchase;
    }
}
