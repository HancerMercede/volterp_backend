using Microsoft.EntityFrameworkCore;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Printing;
using Volterp.ElectronicInvoicing.Xml;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

// The DGII reports read the sales: they are read models, so they do not
// extend the base repository. They hold the context and expose their queries.
public class DgiiReportRepository(VolterpDbContext context) : IDgiiReportRepository
{
    public async Task<IReadOnlyList<Sales607SourceDto>> GetSales607SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The document on paper: the normal fiscal document carries no state,
        // so the one that exists is the one that was issued.
        //
        // The electronic document is not here: the e-CF replaced the 607, so
        // the DGII already has those sales. A sale that went out on paper
        // while the company emits electronic (the contingency) is here: the
        // DGII never received an e-CF of it.
        var paper = await context.NormalFiscalDocuments
            .Join(context.Sales,
                document => document.SaleId,
                sale => sale.Id,
                (document, sale) => new { document, sale })
            .Where(pair => pair.document.CompanyId == companyId
                && pair.sale.Status == SaleStatus.Completed
                && !pair.sale.IsCommercialInvoice
                // A sale whose paper document was replaced by an e-CF (the
                // contingency) is not here: the e-CF is the valid document and
                // the DGII already has it. Reporting both is a double report.
                && !context.ElectronicInvoices.Any(invoice => invoice.SaleId == pair.sale.Id)
                && pair.sale.BusinessDate >= from
                && pair.sale.BusinessDate <= to)
            .Select(pair => new Sales607SourceDto(
                pair.document.Number,
                pair.sale.ReceptorTaxId,
                pair.sale.ClienteName,
                pair.sale.ModifiedENCF,
                pair.sale.BusinessDate,
                pair.document.Subtotal,
                pair.document.Itbis,
                pair.sale.PaymentMethod,
                pair.sale.IncomeType,
                pair.document.Total,
                pair.document.DocumentType))
            .ToListAsync(ct);

        return paper
            .OrderBy(source => source.DocumentDate)
            .ThenBy(source => source.DocumentNumber)
            .ToList();
    }

    public async Task<IReadOnlyList<Sales608SourceDto>> GetSales608SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The documents annulled during the period: the sale was annulled in
        // it, whatever month it was issued in.
        var electronic = await context.ElectronicInvoices
            .Where(invoice => invoice.CompanyId == companyId
                && invoice.Sale.Status == SaleStatus.Voided
                && invoice.Sale.AnnulmentDate >= from
                && invoice.Sale.AnnulmentDate <= to)
            .Select(invoice => new Sales608SourceDto(
                invoice.ENCF,
                invoice.Sale.BusinessDate,
                invoice.Sale.AnnulmentType))
            .ToListAsync(ct);

        var paper = await context.NormalFiscalDocuments
            .Join(context.Sales,
                document => document.SaleId,
                sale => sale.Id,
                (document, sale) => new { document, sale })
            .Where(pair => pair.document.CompanyId == companyId
                && pair.sale.Status == SaleStatus.Voided
                // The paper document of a contingency was replaced by an e-CF:
                // the annulled document is the electronic one.
                && !context.ElectronicInvoices.Any(invoice => invoice.SaleId == pair.sale.Id)
                && pair.sale.AnnulmentDate >= from
                && pair.sale.AnnulmentDate <= to)
            .Select(pair => new Sales608SourceDto(
                pair.document.Number,
                pair.sale.BusinessDate,
                pair.sale.AnnulmentType))
            .ToListAsync(ct);

        return electronic
            .Concat(paper)
            .OrderBy(source => source.DocumentDate)
            .ThenBy(source => source.DocumentNumber)
            .ToList();
    }

    public async Task<IReadOnlyList<Sales606SourceDto>> GetSales606SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The purchases of the period: the ones that were completed, because
        // a purchase that was not completed is not a document yet.
        //
        // The period is the date of the document, which is the business date
        // of the purchase: that is the day that identifies the document, and
        // it is the day the Office Virtual asks for (when an NCF is sent a
        // second time, the original date goes again).
        var purchases = await context.Purchases
            .Where(purchase => purchase.CompanyId == companyId
                && purchase.Status == EntityStatus.Completed
                && purchase.BusinessDate >= from
                && purchase.BusinessDate <= to
                // A line that the Office Virtual would refuse rejects the
                // whole file, not only that line. A purchase without a fiscal
                // document or without the identification of its supplier would
                // produce a line with an empty column, so it stays out of the
                // file. The accountant sees the ones that were left out in the
                // screen of the period.
                && purchase.Ncf != null
                && purchase.Ncf != ""
                && purchase.SupplierTaxId != null
                && purchase.SupplierTaxId != "")
            .Select(purchase => new Sales606SourceDto(
                purchase.SupplierTaxId,
                purchase.PurchaseKind,
                purchase.Ncf,
                purchase.ModifiedNcf,
                purchase.BusinessDate,
                purchase.PaymentDate,
                purchase.PaymentMethod,
                // The lines are what split the amount of the purchase between
                // the goods and the services, and what carries the rate of
                // the ITBIS.
                purchase.Items.Select(item => new Sales606ItemSourceDto(
                    item.Subtotal,
                    item.SupplyKind,
                    item.TaxCode)).ToList()))
            .ToListAsync(ct);

        return purchases
            .OrderBy(source => source.DocumentDate)
            .ThenBy(source => source.DocumentNumber)
            .ToList();
    }

    public async Task<IReadOnlyList<ReceivedEcf606SourceDto>> GetReceivedElectronicInvoiceSourcesAsync(
        Guid companyId, CancellationToken ct = default)
    {
        // The electronic invoices the taxpayer received. The period is not
        // asked for here: the date of the document is inside the signed
        // document, and the query cannot see it, so every document of the
        // company is read and the report keeps the ones of the period.
        var invoices = await context.ReceivedElectronicInvoices
            .Where(invoice => invoice.CompanyId == companyId)
            .OrderBy(invoice => invoice.ENCF)
            .Select(invoice => new { invoice.IssuerTaxId, invoice.ENCF, invoice.SignedXml, invoice.ApprovalStatus, invoice.ReceivedAt })
            .ToListAsync(ct);

        return invoices
            .Select(invoice => Read(
                invoice.IssuerTaxId,
                invoice.ENCF,
                invoice.SignedXml,
                invoice.ApprovalStatus,
                DateOnly.FromDateTime(invoice.ReceivedAt)))
            .ToList();
    }

    public async Task<IReadOnlyList<ExcludedPurchase606SourceDto>> GetExcludedPurchasesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The purchases of the period that the file of the 606 cannot carry:
        // the one without a fiscal document and the one whose supplier has no
        // identification. The rule is the one the file follows, so the two
        // lists are complements: what is here is not in the file.
        var purchases = await context.Purchases
            .Where(purchase => purchase.CompanyId == companyId
                && purchase.Status == EntityStatus.Completed
                && purchase.BusinessDate >= from
                && purchase.BusinessDate <= to
                && (purchase.Ncf == null
                    || purchase.Ncf == ""
                    || purchase.SupplierTaxId == null
                    || purchase.SupplierTaxId == ""))
            .Select(purchase => new
            {
                purchase.Code,
                purchase.Ncf,
                purchase.SupplierName,
                purchase.SupplierTaxId,
                purchase.BusinessDate
            })
            .ToListAsync(ct);

        return purchases
            .OrderBy(purchase => purchase.BusinessDate)
            .ThenBy(purchase => purchase.Code)
            .Select(purchase => new ExcludedPurchase606SourceDto(
                purchase.Code,
                purchase.Ncf,
                purchase.SupplierName,
                purchase.SupplierTaxId,
                ReasonOf(purchase.Ncf)))
            .ToList();
    }

    public async Task<IReadOnlyList<ExcludedReceivedEcf606SourceDto>> GetExcludedReceivedElectronicInvoiceSourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The electronic invoices the taxpayer received in the period that the
        // file of the 606 cannot carry. The period is the day the taxpayer
        // received them: a document that did not read does not carry a date
        // of issue that can be trusted.
        //
        // The period arrives as DateOnly and the column is an instant
        // ('timestamp with time zone'), so the bounds are instants in UTC: a
        // DateOnly converted without a kind would reach Npgsql as
        // Kind=Unspecified and it would refuse it. The upper bound is the
        // first instant of the day after the period, so the last day of the
        // period is inside it.
        var invoices = await context.ReceivedElectronicInvoices
            .Where(invoice => invoice.CompanyId == companyId
                && invoice.ReceivedAt >= from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                && invoice.ReceivedAt < to.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(1))
            .Select(invoice => new
            {
                invoice.IssuerTaxId,
                invoice.ENCF,
                invoice.SignedXml,
                invoice.ApprovalStatus,
                invoice.ReceivedAt
            })
            .OrderBy(invoice => invoice.ENCF)
            .ToListAsync(ct);

        var excluded = new List<ExcludedReceivedEcf606SourceDto>();

        foreach (var invoice in invoices)
        {
            // The same reading the file does: the document that reads and was
            // not rejected is filed, and the other two are not.
            var source = Read(
                invoice.IssuerTaxId,
                invoice.ENCF,
                invoice.SignedXml,
                invoice.ApprovalStatus,
                DateOnly.FromDateTime(invoice.ReceivedAt));

            if (source.ExcludedReason is null)
                continue;

            excluded.Add(new ExcludedReceivedEcf606SourceDto(
                invoice.IssuerTaxId,
                invoice.ENCF,
                DateOnly.FromDateTime(invoice.ReceivedAt),
                invoice.ApprovalStatus == ReceivedElectronicInvoiceApprovalStatus.Rejected
                    ? DgiiExclusionReason.CommercialApprovalRejected
                    : DgiiExclusionReason.DocumentDoesNotRead,
                source.ExcludedReason,
                source.DocumentDate));
        }

        return excluded;
    }

    // The reason a purchase stayed out of the file: the fiscal document
    // first, because the document is the identity of the purchase. A
    // purchase that has a document and no supplier identification is the
    // other case.
    private static string ReasonOf(string? ncf)
        => string.IsNullOrEmpty(ncf)
            ? DgiiExclusionReason.MissingFiscalDocument
            : DgiiExclusionReason.MissingSupplierIdentification;

    // The signed document is the truth about the document: its date, its
    // lines and its amounts are the ones the DGII received. It is read here
    // and it fails closed: a document whose signature does not verify does
    // not read, so it does not reach the file, and the reason it could not
    // be read travels with it for the screen of the period.
    private static ReceivedEcf606SourceDto Read(
        string issuerTaxId,
        string documentNumber,
        string signedXml,
        ReceivedElectronicInvoiceApprovalStatus approvalStatus,
        DateOnly receivedAt)
    {
        // The commercial approval is the DGII's word on the document: one it
        // rejected is not standing, so it is not a purchase to file. It is
        // the same rule the reader follows with a purchase without a fiscal
        // document: one line the Office Virtual refuses rejects the form.
        if (approvalStatus == ReceivedElectronicInvoiceApprovalStatus.Rejected)
        {
            return new ReceivedEcf606SourceDto(
                issuerTaxId,
                documentNumber,
                null,
                [],
                false,
                null,
                null,
                receivedAt,
                "The commercial approval of the document was rejected by the DGII.");
        }

        try
        {
            var document = EcfSignedDocumentReader.Read(signedXml).Document;

            return new ReceivedEcf606SourceDto(
                issuerTaxId,
                document.Identity.ENCF,
                DateOnly.FromDateTime(document.Issuer.IssuedAt),
                document.Items.Select(Item).ToList(),
                document.Identity.LineAmountsIncludeItbis,
                // How the document was paid, in the vocabulary of the signed
                // document: the report asks the same thing in the vocabulary
                // of the 606.
                document.Identity.PaymentType,
                // The document a credit or debit note modifies: the reader of
                // the e-CF already exposes it.
                document.Reference?.ModifiedENCF,
                receivedAt,
                null);
        }
        catch (Exception exception)
        {
            return new ReceivedEcf606SourceDto(
                issuerTaxId,
                documentNumber,
                null,
                [],
                false,
                null,
                null,
                receivedAt,
                exception.Message);
        }
    }

    // The line of the signed document becomes the line of the report: what
    // it is (a good or a service), the amount it carries and the rate of
    // the ITBIS it was made at.
    private static Sales606ItemSourceDto Item(EcfItem item)
        => new(
            item.Amount,
            item.Kind == EcfItemKind.Services ? SupplyKind.Service : SupplyKind.Good,
            item.TaxTreatment);
}
