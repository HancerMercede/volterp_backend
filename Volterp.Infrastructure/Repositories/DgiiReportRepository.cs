using Microsoft.EntityFrameworkCore;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;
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
}
