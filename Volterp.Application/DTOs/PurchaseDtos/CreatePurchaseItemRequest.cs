using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record CreatePurchaseItemRequest(
    Guid? ProductId,
    string? ProductName,
    string? ProductCode,
    int Quantity,
    decimal UnitPrice,
    decimal Subtotal
) : IMapTo<PurchaseItem>
{
    public PurchaseItem MapTo() => new PurchaseItem
    {
        ProductId = ProductId,
        ProductName = ProductName ?? string.Empty,
        ProductCode = ProductCode ?? string.Empty,
        Quantity = Quantity,
        UnitPrice = UnitPrice,
        Subtotal = Subtotal
    };
}
