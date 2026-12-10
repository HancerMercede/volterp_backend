using System.Globalization;
using EitherWay;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Mappers;
using Volterp.Domain.Enums;
using Volterp.Domain.Policies;
using Volterp.Domain.ValueObjects;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.Services;

public class DgiiReportService(IUnitOfWork unitOfWork) : IDgiiReportService
{
    private sealed record Period(int Year, int Month);

    // What the file needs to be named and dated: the month and the RNC of
    // the taxpayer that files it.
    private sealed record Filing(int Year, int Month, string TaxpayerRnc);

    public async Task<Either<Error, Sales607MonthDto>> GetSales607RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        return await ValidPeriod(year, month)
            .FlatMap(async period => await unitOfWork.DgiiReports.GetSales607SourcesAsync(
                companyId,
                new DateOnly(period.Year, period.Month, 1),
                new DateOnly(period.Year, period.Month, DateTime.DaysInMonth(period.Year, period.Month)),
                ct), ex => new Error(ex.Message))
            .Map(Split)
            .Run();
    }

    // The detail of the 607 is the sales of the period. The consumption
    // invoices below the threshold are not in it: they go in the summary of
    // consumption, the module the format asks for beside the file.
    private static Sales607MonthDto Split(IReadOnlyList<Sales607SourceDto> sources)
    {
        var rows = new List<Sales607RowDto>();
        var count = 0;
        var total = 0m;
        var itbis = 0m;

        foreach (var source in sources)
        {
            if (GoesToTheConsumptionSummary(source))
            {
                count++;
                total += source.TotalAmount;
                itbis += source.ItbisInvoiced;
                continue;
            }

            rows.Add(ToRow(source));
        }

        return new Sales607MonthDto(rows, new Sales607ConsumptionSummaryDto(count, total, itbis));
    }

    // A consumption invoice is nominative from the threshold up, and the
    // summary exists below it: that is the same threshold the RFCE uses.
    private static bool GoesToTheConsumptionSummary(Sales607SourceDto source)
        => source.DocumentType == NormalFiscalDocumentType.Consumer
            && source.TotalAmount < BuyerTaxIdPolicy.NominativeFrom;

    public async Task<Either<Error, Sales607TextDto>> GetSales607TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        var company = await unitOfWork.Companies.GetCompanyByIdAsync(companyId, ct);

        return await EitherAsync<Error, Filing>
            .FromRight(new Filing(year, month, company?.TaxId ?? string.Empty))
            .Ensure(filing => filing.Year >= 1 && filing.Year <= 9999,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => filing.Month >= 1 && filing.Month <= 12,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => !string.IsNullOrWhiteSpace(filing.TaxpayerRnc),
                new Error(Constants.DgiiReportTaxpayerRncRequiredMessage))
            .FlatMap(async filing => await BuildSales607TextAsync(filing, companyId, ct), ex => new Error(ex.Message))
            .Run();
    }

    // The file is named after the taxpayer and the period, it opens with the
    // header of the format and it carries one line per fiscal document of
    // the detail.
    private async Task<Sales607TextDto> BuildSales607TextAsync(Filing filing, Guid companyId, CancellationToken ct)
    {
        var sources = await unitOfWork.DgiiReports.GetSales607SourcesAsync(
            companyId,
            new DateOnly(filing.Year, filing.Month, 1),
            new DateOnly(filing.Year, filing.Month, DateTime.DaysInMonth(filing.Year, filing.Month)),
            ct);

        var rows = Split(sources).Rows;

        return new Sales607TextDto(
            Sales607TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month),
            Sales607TextWriter.Write(rows, filing.TaxpayerRnc, filing.Year, filing.Month));
    }

    public async Task<Either<Error, IReadOnlyList<Sales608RowDto>>> GetSales608RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        return await ValidPeriod(year, month)
            .FlatMap(async period => await unitOfWork.DgiiReports.GetSales608SourcesAsync(
                companyId,
                new DateOnly(period.Year, period.Month, 1),
                new DateOnly(period.Year, period.Month, DateTime.DaysInMonth(period.Year, period.Month)),
                ct), ex => new Error(ex.Message))
            .Map(sources => (IReadOnlyList<Sales608RowDto>)RowsOf(sources))
            .Run();
    }

    public async Task<Either<Error, Sales608TextDto>> GetSales608TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        var company = await unitOfWork.Companies.GetCompanyByIdAsync(companyId, ct);

        return await EitherAsync<Error, Filing>
            .FromRight(new Filing(year, month, company?.TaxId ?? string.Empty))
            .Ensure(filing => filing.Year >= 1 && filing.Year <= 9999,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => filing.Month >= 1 && filing.Month <= 12,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => !string.IsNullOrWhiteSpace(filing.TaxpayerRnc),
                new Error(Constants.DgiiReportTaxpayerRncRequiredMessage))
            .FlatMap(async filing => await BuildSales608TextAsync(filing, companyId, ct), ex => new Error(ex.Message))
            .Run();
    }

    private async Task<Sales608TextDto> BuildSales608TextAsync(Filing filing, Guid companyId, CancellationToken ct)
    {
        var sources = await unitOfWork.DgiiReports.GetSales608SourcesAsync(
            companyId,
            new DateOnly(filing.Year, filing.Month, 1),
            new DateOnly(filing.Year, filing.Month, DateTime.DaysInMonth(filing.Year, filing.Month)),
            ct);

        return new Sales608TextDto(
            Sales608TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month),
            Sales608TextWriter.Write(RowsOf(sources), filing.TaxpayerRnc, filing.Year, filing.Month));
    }

    // A document annulled before the type of the annulment existed cannot be
    // filed: its casilla would be empty and the Office Virtual refuses the
    // line. Those rows stay out of the report.
    private static List<Sales608RowDto> RowsOf(IReadOnlyList<Sales608SourceDto> sources)
        => sources.Where(source => source.AnnulmentType.HasValue).Select(ToRow).ToList();

    private static Sales608RowDto ToRow(Sales608SourceDto source)
        => new(source.DocumentNumber, source.DocumentDate, ((int)source.AnnulmentType!.Value).ToString("00"));

    public async Task<Either<Error, IReadOnlyList<Sales606RowDto>>> GetSales606RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        return await ValidPeriod(year, month)
            .FlatMap(async period => await unitOfWork.DgiiReports.GetSales606SourcesAsync(
                companyId,
                new DateOnly(period.Year, period.Month, 1),
                new DateOnly(period.Year, period.Month, DateTime.DaysInMonth(period.Year, period.Month)),
                ct), ex => new Error(ex.Message))
            .Map(sources => (IReadOnlyList<Sales606RowDto>)RowsOf(sources))
            .Run();
    }

    public async Task<Either<Error, Sales606TextDto>> GetSales606TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default)
    {
        var company = await unitOfWork.Companies.GetCompanyByIdAsync(companyId, ct);

        return await EitherAsync<Error, Filing>
            .FromRight(new Filing(year, month, company?.TaxId ?? string.Empty))
            .Ensure(filing => filing.Year >= 1 && filing.Year <= 9999,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => filing.Month >= 1 && filing.Month <= 12,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(filing => !string.IsNullOrWhiteSpace(filing.TaxpayerRnc),
                new Error(Constants.DgiiReportTaxpayerRncRequiredMessage))
            .FlatMap(filing => BuildSales606TextAsync(filing, companyId, ct))
            .Run();
    }

    // The file is named after the taxpayer and the period, it opens with the
    // header of the format and it carries one line per purchase of the
    // period.
    private async Task<Either<Error, Sales606TextDto>> BuildSales606TextAsync(
        Filing filing, Guid companyId, CancellationToken ct)
    {
        var sources = await unitOfWork.DgiiReports.GetSales606SourcesAsync(
            companyId,
            new DateOnly(filing.Year, filing.Month, 1),
            new DateOnly(filing.Year, filing.Month, DateTime.DaysInMonth(filing.Year, filing.Month)),
            ct);

        var rows = RowsOf(sources);

        return await EitherAsync<Error, IReadOnlyList<Sales606RowDto>>
            .FromRight(rows)
            // The instructivo admits ten thousand records in the 606: a file
            // with more is refused by the Office Virtual, so it is not
            // written.
            .Ensure(list => list.Count <= Sales606TextWriter.MaxRecords,
                new Error(Sales606TextWriter.MaxRecordsExceededMessage))
            .Map(list => new Sales606TextDto(
                Sales606TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month),
                Sales606TextWriter.Write(list, filing.TaxpayerRnc, filing.Year, filing.Month)))
            .Run();
    }

    // The row of a purchase carries the twenty-three fields of the
    // instructivo in its order. The amounts that describe the operation come
    // from the lines of the purchase; the withholdings and the other taxes
    // that the domain does not carry stay empty.
    private static List<Sales606RowDto> RowsOf(IReadOnlyList<Sales606SourceDto> sources)
        => sources.Select(ToRow).ToList();

    private static Sales606RowDto ToRow(Sales606SourceDto source)
    {
        var services = AmountOf(source.Items, SupplyKind.Service);
        var goods = AmountOf(source.Items, SupplyKind.Good);

        return new Sales606RowDto(
            SupplierIdentification: source.SupplierIdentification,
            IdentificationType: SupplierIdentificationType(source.SupplierIdentification),
            PurchaseKind: ((int)source.PurchaseKind).ToString(CultureInfo.InvariantCulture),
            DocumentNumber: source.DocumentNumber,
            ModifiedDocumentNumber: source.ModifiedDocumentNumber,
            DocumentDate: source.DocumentDate,
            PaymentDate: source.PaymentDate,
            ServicesAmount: services,
            GoodsAmount: goods,
            TotalAmount: services + goods,
            ItbisInvoiced: ItbisOf(source.Items),
            ItbisWithheld: null,
            ItbisSubjectToProportionality: null,
            ItbisTakenToCost: null,
            ItbisToAdvance: null,
            ItbisPerceivedInPurchases: null,
            IncomeTaxWithholdingType: null,
            IncomeTaxWithheldAmount: null,
            IsrPerceivedInPurchases: null,
            SelectiveConsumptionTax: null,
            OtherTaxes: null,
            LegalTipAmount: null,
            PaymentMethod: ((int)source.PaymentMethod).ToString(CultureInfo.InvariantCulture));
    }

    // The amount of the lines of a kind: the format splits the amount of the
    // purchase between the services (the eighth casilla) and the goods (the
    // ninth one).
    private static decimal AmountOf(IReadOnlyList<Sales606ItemSourceDto> items, SupplyKind kind)
        => items.Where(item => item.SupplyKind == kind).Sum(item => item.Subtotal);

    // The ITBIS of the purchase: the rate of every line times the amount of
    // the line, rounded at the line, the way the sale does it.
    private static decimal ItbisOf(IReadOnlyList<Sales606ItemSourceDto> items)
        => items.Sum(item => decimal.Round(item.Subtotal * EcfTaxRates.FractionOf(item.TaxCode), 2));

    // The format asks for the type of the identification of the supplier: one
    // for a company RNC and two for a cedula. The type is not stored: it is
    // derived from the identification itself, the way the 607 derives the
    // type of the buyer. The 606 has no third type, so an identification
    // that is not an RNC is reported as a cedula.
    private static string SupplierIdentificationType(string? supplierIdentification)
    {
        if (string.IsNullOrWhiteSpace(supplierIdentification))
            return "2";

        if (!Rnc.TryParse(supplierIdentification, out var rnc))
            return "2";

        return rnc.Type == RncType.PersonaJuridica ? "1" : "2";
    }

    private static EitherAsync<Error, Period> ValidPeriod(int year, int month)
        => EitherAsync<Error, Period>
            .FromRight(new Period(year, month))
            .Ensure(period => period.Year >= 1 && period.Year <= 9999,
                new Error(Constants.DgiiReportPeriodInvalidMessage))
            .Ensure(period => period.Month >= 1 && period.Month <= 12,
                new Error(Constants.DgiiReportPeriodInvalidMessage));

    // The row carries the twenty-three fields of the instructivo in its order.
    // The ones the domain does not carry yet stay empty: the format has the
    // space, the data does not exist yet.
    private static Sales607RowDto ToRow(Sales607SourceDto source)
    {
        var payment = PaymentOf(source.PaymentMethod, source.TotalAmount);

        return new Sales607RowDto(
            BuyerIdentification: source.BuyerIdentification,
            IdentificationType: IdentificationType(source.BuyerIdentification),
            DocumentNumber: source.DocumentNumber,
            ModifiedDocumentNumber: source.ModifiedDocumentNumber,
            IncomeType: ((int)source.IncomeType).ToString(),
            DocumentDate: source.DocumentDate,
            RetentionDate: null,
            InvoicedAmount: source.InvoicedAmount,
            ItbisInvoiced: source.ItbisInvoiced,
            ItbisWithheld: null,
            ItbisPerceived: null,
            IncomeTaxWithheld: null,
            IsrPerceived: null,
            SelectiveConsumptionTax: null,
            OtherTaxes: null,
            LegalTipAmount: null,
            CashAmount: payment.Cash,
            ChequeTransferDepositAmount: payment.ChequeTransferDeposit,
            DebitCreditCardAmount: payment.DebitCreditCard,
            CreditSaleAmount: payment.CreditSale,
            GiftVoucherAmount: payment.GiftVoucher,
            BarterAmount: payment.Barter,
            OtherSaleFormsAmount: payment.Other);
    }

    // The format asks for the amount of every form of payment, and the sum of
    // those amounts has to be the total of the invoice. A sale is paid in one
    // form, so that form carries the total (the amounts include the taxes)
    // and the others stay empty.
    private sealed record PaymentAmounts(
        decimal? Cash = null,
        decimal? ChequeTransferDeposit = null,
        decimal? DebitCreditCard = null,
        decimal? CreditSale = null,
        decimal? GiftVoucher = null,
        decimal? Barter = null,
        decimal? Other = null);

    private static PaymentAmounts PaymentOf(PaymentMethod method, decimal total) => method switch
    {
        PaymentMethod.Cash => new(Cash: total),
        PaymentMethod.ChequeTransferDeposit => new(ChequeTransferDeposit: total),
        PaymentMethod.DebitCreditCard => new(DebitCreditCard: total),
        PaymentMethod.CreditSale => new(CreditSale: total),
        PaymentMethod.GiftVoucher => new(GiftVoucher: total),
        PaymentMethod.Barter => new(Barter: total),
        PaymentMethod.Other => new(Other: total),
        _ => new()
    };

    // The format asks for the type of the buyer's identification: one for a
    // company RNC, two for a citizen id and three for anything else (a
    // passport, another tax identification, or no identification at all).
    private static string IdentificationType(string? buyerIdentification)
    {
        if (string.IsNullOrWhiteSpace(buyerIdentification))
            return "3";

        if (!Rnc.TryParse(buyerIdentification, out var rnc))
            return "3";

        return rnc.Type == RncType.PersonaJuridica ? "1" : "2";
    }
}
