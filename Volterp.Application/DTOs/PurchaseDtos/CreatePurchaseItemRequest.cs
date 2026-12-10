using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record CreatePurchaseItemRequest(
    Guid? ProductId,
    string? ProductName,
    string? ProductCode,
    int Quantity,
    decimal UnitPrice,
    decimal Subtotal,
    SupplyKind? SupplyKind = null
) : IMapTo<PurchaseItem>
{
    public PurchaseItem MapTo()
    {
        var item = new PurchaseItem
        {
            ProductId = ProductId,
            ProductName = ProductName ?? string.Empty,
            ProductCode = ProductCode ?? string.Empty,
            Quantity = Quantity,
            UnitPrice = UnitPrice,
            Subtotal = Subtotal
        };

        // The line says whether it is a good or a service: it is what splits
        // the amount of the line between the goods and the services of the
        // format 606. The company works with inventory and products, so a
        // line that does not say what it is is a good.
        //
        // The rate of the line is NOT copied here: it is the copy of the rate
        // of the product and the service owns that decision.
        item.SupplyKind = SupplyKind ?? Volterp.Domain.Enums.SupplyKind.Good;

        return item;
    }
}
