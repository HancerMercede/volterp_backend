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
}
