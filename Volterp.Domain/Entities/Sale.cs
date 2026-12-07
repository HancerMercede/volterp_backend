using Volterp.Domain.Abstractions;
using Volterp.Domain.Enums;
using Volterp.Domain.Exceptions;
using Volterp.Domain.Policies;
using Volterp.Domain.Time;
using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Xml;

namespace Volterp.Domain.Entities;

public class Sale : AuditEntity, ITenantScoped
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    
    /// <summary>
    /// The business date this sale belongs to, resolved in the business timezone.
    /// Reporting windows and buckets read this column, never the UTC instant.
    /// </summary>
    public DateOnly BusinessDate { get; set; } = BusinessCalendar.Today(DateTime.UtcNow);

    public Guid? ClienteId { get; set; }
    public string? ClienteName { get; set; }
    
    public SaleStatus Status { get; set; } = SaleStatus.Pending;
    
    public EcfDocumentType DocumentType { get; set; } = EcfDocumentType.Consumer;

    /// <summary>The sale leaves without a fiscal document: it is an internal sale note.</summary>
    public bool IsCommercialInvoice { get; set; }
    public string? ReceptorTaxId { get; set; }

    // The RNC that issues this sale. Empty means the RNC of the tenant
    // itself; a branch of the tenant issues with its own RNC.
    public string? IssuerTaxId { get; set; }

    // The document a credit or debit note modifies: a note never edits the
    // document it corrects, it points at it.
    public string? ModifiedENCF { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public EcfModificationCode? ModificationCode { get; set; }
    public string? ModificationReason { get; set; }

    public bool HasDocumentReference =>
        !string.IsNullOrWhiteSpace(ModifiedENCF)
        && ModifiedAt is not null
        && ModificationCode is not null;
    
    public decimal Subtotal { get; set; }
    public decimal Itbis { get; set; }
    public decimal Total { get; set; }

    /// <summary>The form the sale was paid in: the format 607 reports the sale in one of its payment casillas.</summary>
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    /// <summary>The type of income the sale is: the format 607 reports it in its income casilla.</summary>
    public IncomeType IncomeType { get; set; } = IncomeType.OperatingIncome;
    
    public string? Notes { get; set; }

    /// <summary>Why the sale was annulled: a void without a reason is an audit hole.</summary>
    public string? VoidReason { get; set; }

    /// <summary>The type of the annulment: the format 608 reports it in one of its three casillas.</summary>
    public AnnulmentType? AnnulmentType { get; set; }

    /// <summary>The business day the sale was annulled: the annulled document belongs to the month it was annulled in.</summary>
    public DateOnly? AnnulmentDate { get; set; }

    /// <summary>The actor who annulled the sale.</summary>
    public Guid? VoidedBy { get; set; }

    /// <summary>When the sale was annulled.</summary>
    public DateTime? VoidedAt { get; set; }

    public Company Company { get; set; } = null!;
    public ICollection<SaleItem> Items { get; set; } = new List<SaleItem>();
    public ICollection<ElectronicInvoice> ElectronicInvoices { get; set; } = new List<ElectronicInvoice>();

    // The sale can be completed when it is pending, it carries items and the
    // document it needs names its buyer. The guards run before anything is
    // written: the entry of the journal and the fiscal document both depend
    // on the completion being legal.
    public void EnsureItCanComplete()
    {
        if (Status != SaleStatus.Pending)
            throw new InvalidSaleStateTransitionException(Status.ToString(), SaleStatus.Completed.ToString());

        if (Items.Count == 0)
            throw new InvalidSaleStateTransitionException(
                Status.ToString(), SaleStatus.Completed.ToString(),
                "Sale must have at least one item before completion.");

        if (BuyerTaxIdPolicy.Requires(DocumentType, Total) && string.IsNullOrWhiteSpace(ReceptorTaxId))
            throw new InvalidSaleStateTransitionException(
                Status.ToString(), SaleStatus.Completed.ToString(),
                DocumentType == EcfDocumentType.FiscalCredit
                    ? "Sale must have the receptor tax id to be completed as a fiscal credit."
                    : "Sale must have the receptor tax id to be completed as a consumption invoice of RD$250,000 or more.");
    }

    public void Complete()
    {
        EnsureItCanComplete();

        Status = SaleStatus.Completed;
    }

    // The tax id of the buyer. The sale carries it: the cashier asks for it
    // at the counter and writes it down. A request that does not name a buyer
    // does not erase the one the sale already has.
    public void SetReceptorTaxId(string? taxId)
    {
        if (string.IsNullOrWhiteSpace(taxId))
            return;

        ReceptorTaxId = taxId.Trim();
    }

    public void Cancel()
    {
        if (Status != SaleStatus.Pending)
            throw new InvalidSaleStateTransitionException(Status.ToString(), SaleStatus.Cancelled.ToString());

        Status = SaleStatus.Cancelled;
    }

    /// <summary>
    /// The annulment of a completed sale: the entry is reversed, the items return to
    /// the inventory and the sale stays visible with the reason and the actor.
    /// </summary>
    public void Void(string reason, AnnulmentType annulmentType)
    {
        if (Status != SaleStatus.Completed)
            throw new InvalidSaleStateTransitionException(Status.ToString(), SaleStatus.Voided.ToString());

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("The reason of the void is required.", nameof(reason));

        Status = SaleStatus.Voided;
        VoidReason = reason;
        AnnulmentType = annulmentType;
        AnnulmentDate = BusinessCalendar.Today(DateTime.UtcNow);
        VoidedAt = DateTime.UtcNow;
    }

    public void AddItem(Guid productId, string? productName, int quantity, decimal unitPrice, TaxCode taxCode)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive.", nameof(quantity));

        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        var subtotal = quantity * unitPrice;

        Items.Add(new SaleItem
        {
            ProductId = productId,
            ProductName = productName ?? string.Empty,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Subtotal = subtotal,
            TaxCode = taxCode
        });

        CalculateTotals();
    }

    public void RemoveItem(Guid productId)
    {
        var item = Items.FirstOrDefault(i => i.ProductId == productId);
        if (item is null)
            return;

        Items.Remove(item);

        CalculateTotals();
    }

    public void CalculateTotals()
    {
        var subtotal = 0m;
        var itbis = 0m;

        foreach (var item in Items)
        {
            subtotal += item.Subtotal;
            itbis += decimal.Round(item.Subtotal * TaxRate(item.TaxCode), 2);
        }

        Subtotal = decimal.Round(subtotal, 2);
        Itbis = decimal.Round(itbis, 2);
        Total = Subtotal + Itbis;
    }

    private static decimal TaxRate(TaxCode taxCode) => EcfTaxRates.FractionOf(taxCode);
}


public class SaleItem
{
    public Guid Id { get; set; }
    public Guid SaleId { get; set; }
    
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductCategory { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductImageUrl { get; set; }
    
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Subtotal { get; set; }
    public TaxCode TaxCode { get; set; } = TaxCode.ItbisTasa1;

    public Sale Sale { get; set; } = null!;
}
