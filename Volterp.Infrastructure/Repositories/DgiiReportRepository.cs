using Microsoft.EntityFrameworkCore;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

// The DGII reports read the sales: they are read models, so they do not
// extend the base repository. They hold the context and expose their queries.
public class DgiiReportRepository(VolterpDbContext context) : IDgiiReportRepository
{
    public async Task<IReadOnlyList<Sales607SourceDto>> GetSales607SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        // The electronic document: the one that left the draft. A document the
        // DGII rejected never was a sale to report, and an annulled one belongs
        // to the 608 of the month it was annulled.
        var electronic = await context.ElectronicInvoices
            .Where(invoice => invoice.CompanyId == companyId
                && invoice.Status != EcfStatus.Draft
                && invoice.Status != EcfStatus.Rejected
                && invoice.Status != EcfStatus.Annulled
                && invoice.Sale.Status == SaleStatus.Completed
                && !invoice.Sale.IsCommercialInvoice
                && invoice.Sale.BusinessDate >= from
                && invoice.Sale.BusinessDate <= to)
            .Select(invoice => new Sales607SourceDto(
                invoice.ENCF,
                invoice.Sale.ReceptorTaxId,
                invoice.Sale.ClienteName,
                invoice.Sale.ModifiedENCF,
                invoice.Sale.BusinessDate,
                invoice.Subtotal,
                invoice.Itbis,
                invoice.Sale.PaymentMethod,
                invoice.Sale.IncomeType,
                invoice.Total))
            .ToListAsync(ct);

        // The document on paper: the normal fiscal document carries no state,
        // so the one that exists is the one that was issued.
        var paper = await context.NormalFiscalDocuments
            .Join(context.Sales,
                document => document.SaleId,
                sale => sale.Id,
                (document, sale) => new { document, sale })
            .Where(pair => pair.document.CompanyId == companyId
                && pair.sale.Status == SaleStatus.Completed
                && !pair.sale.IsCommercialInvoice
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
                pair.document.Total))
            .ToListAsync(ct);

        return electronic
            .Concat(paper)
            .OrderBy(source => source.DocumentDate)
            .ThenBy(source => source.DocumentNumber)
            .ToList();
    }
}
