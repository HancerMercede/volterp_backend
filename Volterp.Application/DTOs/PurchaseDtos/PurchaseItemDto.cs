using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record PurchaseItemDto : IMapFrom<PurchaseItem>
{
    public Guid Id { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Subtotal { get; set; }

    /// <summary>
    /// What the line is: a good or a service. It is what splits the amount of
    /// the line between the goods and the services of the format 606.
    /// </summary>
    public SupplyKind SupplyKind { get; set; } = SupplyKind.Good;

    public void MapFrom(PurchaseItem source)
    {
        Id = source.Id;
        ProductId = source.ProductId;
        ProductName = source.ProductName;
        ProductCode = source.ProductCode;
        Quantity = source.Quantity;
        UnitPrice = source.UnitPrice;
        Subtotal = source.Subtotal;
        SupplyKind = source.SupplyKind;
    }
}
