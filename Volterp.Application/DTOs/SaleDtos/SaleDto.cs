using Volterp.Application.DTOs.ElectronicInvoiceDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.DTOs.SaleDtos;

public record SaleDto:IMapFrom<Sale>
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? ClienteId { get; set; }
    public string? ClienteName { get; set; }
    public SaleStatus Status { get; set; }
    public EcfDocumentType DocumentType { get; set; }
    public bool IsCommercialInvoice { get; set; }
    public string? ReceptorTaxId { get; set; }
    public string? IssuerTaxId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Itbis { get; set; }
    public decimal Total { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? VoidReason { get; set; }
    public Guid? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    public List<SaleItemDto>? Items { get; set; }

    // The caller needs the document to show its state and to ask for it to
    // be signed again.
    public Guid? ElectronicInvoiceId { get; set; }

    // The state of the document, with the words of the DGII. The coarse
    // state below only says what is still open, and a document that the DGII
    // already accepted has nothing open: without this the caller would not
    // know that the document was accepted at all.
    public EcfStatus? FiscalStatus { get; set; }

    public EcfFiscalState? FiscalState { get; set; }
    public string? FiscalNote { get; set; }

    // The accounting facts of the sale: the form it was paid in, the type of
    // income and the annulment of the document. They belong to the reports of
    // the DGII: the screen of the accounting module reads them, and the
    // screens of the business do not show them.
    public PaymentMethod PaymentMethod { get; set; }
    public IncomeType IncomeType { get; set; }
    public AnnulmentType? AnnulmentType { get; set; }
    public DateOnly? AnnulmentDate { get; set; }

    public void MapFrom(Sale source)
    {
        Id = source.Id;
        CompanyId = source.CompanyId;
        Code = source.Code;
        ClienteId = source.ClienteId;
        ClienteName = source.ClienteName;
        Status = source.Status;
        DocumentType = source.DocumentType;
        IsCommercialInvoice = source.IsCommercialInvoice;
        ReceptorTaxId = source.ReceptorTaxId;
        IssuerTaxId = source.IssuerTaxId;
        Subtotal = source.Subtotal;
        Itbis = source.Itbis;
        Total = source.Total;
        Notes = source.Notes;
        CreatedAt = source.CreatedAt;
        UpdatedAt = source.UpdatedAt;
        VoidReason = source.VoidReason;
        VoidedBy = source.VoidedBy;
        VoidedAt = source.VoidedAt;
        Items = source.Items.Select(i =>
        {
            var dto = new SaleItemDto();
            dto.MapFrom(i);
            return dto;
        }).ToList();

        var invoice = source.ElectronicInvoices.FirstOrDefault();

        ElectronicInvoiceId = invoice?.Id;
        FiscalStatus = invoice?.Status;
        FiscalState = invoice is null ? null : EcfFiscalStateClassifier.Classify(invoice.Status, invoice.RequiresReview);
        // The note of the verdict is text that came from outside: the
        // conversation with the DGII carries its token, and what leaves the
        // API never carries a credential.
        FiscalNote = invoice is null ? null : RawResponseSanitizer.Redact(invoice.VerdictNote);

        PaymentMethod = source.PaymentMethod;
        IncomeType = source.IncomeType;
        AnnulmentType = source.AnnulmentType;
        AnnulmentDate = source.AnnulmentDate;
    }

}
