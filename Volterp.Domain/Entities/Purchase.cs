using Volterp.Domain.Abstractions;
using Volterp.Domain.Enums;
using Volterp.Domain.Exceptions;
using Volterp.Domain.Time;
using Volterp.ElectronicInvoicing;

namespace Volterp.Domain.Entities;

public class Purchase : AuditEntity, ITenantScoped
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public EntityStatus Status { get; set; } = EntityStatus.Pending;
    public decimal Total { get; set; }
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    /// The identification of the supplier when the purchase was made: the
    /// purchase keeps the fact it had, the way the sale keeps the tax id of
    /// its buyer. The type of the identification is not stored: it is derived
    /// when the report is read.
    /// </summary>
    public string? SupplierTaxId { get; set; }

    /// <summary>The fiscal document of the purchase: 11 or 13 positions.</summary>
    public string? Ncf { get; set; }

    /// <summary>The fiscal document a debit or credit note modifies.</summary>
    public string? ModifiedNcf { get; set; }

    /// <summary>
    /// The day the document was paid. It is empty on purpose: when the
    /// document was not paid, the format 606 leaves the column blank.
    /// </summary>
    public DateOnly? PaymentDate { get; set; }

    /// <summary>The form the purchase was paid in: the format 606 reports it in its last casilla.</summary>
    public PurchasePaymentMethod PaymentMethod { get; set; } = PurchasePaymentMethod.Cash;

    /// <summary>
    /// The kind of goods and services bought: the format 606 reports it in
    /// its third casilla. It classifies the document, not the line.
    /// </summary>
    public PurchaseKind PurchaseKind { get; set; } = PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale;

    /// <summary>
    /// The business date this purchase belongs to, resolved in the business timezone.
    /// Reporting windows and buckets read this column, never the UTC instant.
    /// </summary>
    public DateOnly BusinessDate { get; set; } = BusinessCalendar.Today(DateTime.UtcNow);

    public Company Company { get; set; } = null!;
    public Supplier? Supplier { get; set; }
    public ICollection<PurchaseItem> Items { get; set; } = new List<PurchaseItem>();

    public void Complete()
    {
        if (Status != EntityStatus.Pending)
            throw new InvalidSaleStateTransitionException(Status.ToString(), EntityStatus.Completed.ToString());

        if (Items.Count == 0)
            throw new InvalidSaleStateTransitionException(
                Status.ToString(), EntityStatus.Completed.ToString(),
                "Purchase must have at least one item before completion.");

        Status = EntityStatus.Completed;
    }

    public void Cancel()
    {
        if (Status != EntityStatus.Pending)
            throw new InvalidSaleStateTransitionException(Status.ToString(), EntityStatus.Cancelled.ToString());

        Status = EntityStatus.Cancelled;
    }

    public void AddItem(
        Guid? productId,
        string productName,
        int quantity,
        decimal unitPrice,
        TaxCode taxCode = TaxCode.NoFacturable,
        SupplyKind supplyKind = SupplyKind.Good)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive.", nameof(quantity));

        var subtotal = quantity * unitPrice;

        Items.Add(new PurchaseItem
        {
            ProductId = productId,
            ProductName = productName,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Subtotal = subtotal,
            TaxCode = taxCode,
            SupplyKind = supplyKind
        });

        Total += subtotal;
    }

    public void RemoveItem(Guid? productId)
    {
        var item = Items.FirstOrDefault(i => i.ProductId == productId);
        if (item is null)
            return;

        Total -= item.Subtotal;
        Items.Remove(item);
    }
}
