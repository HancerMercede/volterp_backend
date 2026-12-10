using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;

namespace Volterp.Domain.Entities;

public class PurchaseItem
{
    public Guid Id { get; set; }
    public Guid PurchaseId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Subtotal { get; set; }

    /// <summary>
    /// The ITBIS rate of the line: a copy of the rate of the product when the
    /// purchase was made. The purchase keeps the rate it was made at, even if
    /// the product is re-rated later.
    /// </summary>
    public TaxCode TaxCode { get; set; } = TaxCode.NoFacturable;

    /// <summary>
    /// What the line is: a good or a service. It is what splits the amount of
    /// the line between the goods and the services of the format 606. The
    /// company works with inventory and products, so it is a good by default.
    /// </summary>
    public SupplyKind SupplyKind { get; set; } = SupplyKind.Good;

    public Purchase Purchase { get; set; } = null!;
}
