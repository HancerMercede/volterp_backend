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
using Volterp.ElectronicInvoicing.Xml;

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
            .FlatMap(async period => await RowsOf(period, companyId, ct), ex => new Error(ex.Message))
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
    // header of the format and it carries one line per fiscal document of the
    // period.
    private async Task<Either<Error, Sales606TextDto>> BuildSales606TextAsync(
        Filing filing, Guid companyId, CancellationToken ct)
    {
        var rows = await RowsOf(new Period(filing.Year, filing.Month), companyId, ct);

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

    // The rows of the 606 of a period: the purchases of the ERP and the
    // electronic invoices the taxpayer received, one line per fiscal
    // document.
    private async Task<IReadOnlyList<Sales606RowDto>> RowsOf(
        Period period, Guid companyId, CancellationToken ct)
    {
        var from = new DateOnly(period.Year, period.Month, 1);
        var to = new DateOnly(period.Year, period.Month, DateTime.DaysInMonth(period.Year, period.Month));

        var purchases = await unitOfWork.DgiiReports.GetSales606SourcesAsync(companyId, from, to, ct);
        var received = await unitOfWork.DgiiReports.GetReceivedElectronicInvoiceSourcesAsync(companyId, ct);

        return BuildRows(purchases, received, from, to);
    }

    public async Task<Either<Error, DgiiPeriodSummaryDto>> GetPeriodSummaryAsync(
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
            .FlatMap(async filing => await BuildPeriodSummaryAsync(filing, companyId, ct), ex => new Error(ex.Message))
            .Run();
    }

    // The summary of the period: the taxpayer that files, the three formats
    // with the count of records their file carries and the name of that
    // file, and what stayed out of the file.
    //
    // The counts are the ones of the files: the detail of the 607 (the
    // consumption invoices below the threshold do not go in it), the
    // annulled documents of the 608 and the fiscal documents of the 606.
    private async Task<DgiiPeriodSummaryDto> BuildPeriodSummaryAsync(
        Filing filing, Guid companyId, CancellationToken ct)
    {
        var from = new DateOnly(filing.Year, filing.Month, 1);
        var to = new DateOnly(filing.Year, filing.Month, DateTime.DaysInMonth(filing.Year, filing.Month));

        var sales = await unitOfWork.DgiiReports.GetSales607SourcesAsync(companyId, from, to, ct);
        var annulled = await unitOfWork.DgiiReports.GetSales608SourcesAsync(companyId, from, to, ct);
        var purchases = await unitOfWork.DgiiReports.GetSales606SourcesAsync(companyId, from, to, ct);
        var received = await unitOfWork.DgiiReports.GetReceivedElectronicInvoiceSourcesAsync(companyId, ct);
        var excludedPurchases = await unitOfWork.DgiiReports.GetExcludedPurchasesAsync(companyId, from, to, ct);
        var excludedReceived = await unitOfWork.DgiiReports.GetExcludedReceivedElectronicInvoiceSourcesAsync(
            companyId, from, to, ct);

        return new DgiiPeriodSummaryDto(
            filing.TaxpayerRnc,
            filing.Year,
            filing.Month,
            [
                new DgiiFormatFileDto("607", Split(sales).Rows.Count,
                    Sales607TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month)),
                new DgiiFormatFileDto("608", RowsOf(annulled).Count,
                    Sales608TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month)),
                new DgiiFormatFileDto("606", BuildRows(purchases, received, from, to).Count,
                    Sales606TextWriter.FileName(filing.TaxpayerRnc, filing.Year, filing.Month))
            ],
            new DgiiPeriodMissingDto(
                excludedPurchases.Select(purchase => new DgiiExcludedPurchaseDto(
                    purchase.Code,
                    purchase.DocumentNumber,
                    purchase.SupplierName,
                    purchase.SupplierIdentification,
                    purchase.Reason)).ToList(),
                excludedReceived.Select(ToExcludedDocument)
                    .Concat(ExcludedWithoutPaymentMethod(purchases, received, from, to).Select(ToExcludedDocument))
                    .ToList()));
    }

    // The electronic document the taxpayer received that stayed out of the
    // file, as the screen of the period shows it.
    private static DgiiExcludedElectronicDocumentDto ToExcludedDocument(ExcludedReceivedEcf606SourceDto document)
        => new(
            document.DocumentNumber,
            document.IssuerTaxId,
            document.ReceivedDate,
            document.Reason,
            document.Detail,
            document.DocumentDate);

    // The received documents that stay out of the file of a period because
    // they do not say how they were paid in the vocabulary of the 606 and no
    // purchase of the ERP carries the form of payment for them. The
    // accountant has to know that they are not in the file, so the reason
    // travels with them.
    private static List<ExcludedReceivedEcf606SourceDto> ExcludedWithoutPaymentMethod(
        IReadOnlyList<Sales606SourceDto> purchases,
        IReadOnlyList<ReceivedEcf606SourceDto> received,
        DateOnly from,
        DateOnly to)
    {
        var excluded = new List<ExcludedReceivedEcf606SourceDto>();

        foreach (var document in received)
        {
            // The document that does not read is reported by the reader, with
            // its own reason.
            if (document.DocumentDate is null)
                continue;

            // The period of the document is the one of its date of issue: it
            // is the file it would have been in.
            if (document.DocumentDate < from || document.DocumentDate > to)
                continue;

            // The purchase of the ERP is the source of the form of payment
            // when there is one: the document is filed with it.
            var hasPurchase = purchases.Any(purchase => IsTheSameDocument(purchase, document));

            if (!CannotBeFiled(document, hasPurchase))
                continue;

            excluded.Add(new ExcludedReceivedEcf606SourceDto(
                document.IssuerTaxId,
                document.DocumentNumber,
                document.ReceivedAt,
                DgiiExclusionReason.MissingPaymentMethod,
                "The electronic document does not say how it was paid in the vocabulary of the 606, and no purchase of the ERP carries the form of payment for it.",
                document.DocumentDate));
        }

        return excluded;
    }

    // The two records of one fiscal document: the purchase of the ERP and
    // the electronic invoice the taxpayer received are the same document when
    // they carry the same document number.
    private static bool IsTheSameDocument(Sales606SourceDto purchase, ReceivedEcf606SourceDto document)
        => string.Equals(
            purchase.DocumentNumber?.Trim(),
            document.DocumentNumber?.Trim(),
            StringComparison.OrdinalIgnoreCase);

    // One line per fiscal document: a purchase of the ERP and an electronic
    // invoice the taxpayer received that carry the same document number are
    // the same document, and the Office Virtual refuses a document that is
    // reported twice.
    private static List<Sales606RowDto> BuildRows(
        IReadOnlyList<Sales606SourceDto> purchases,
        IReadOnlyList<ReceivedEcf606SourceDto> received,
        DateOnly from,
        DateOnly to)
    {
        var documents = new Dictionary<string, Document606>(StringComparer.OrdinalIgnoreCase);

        foreach (var purchase in purchases)
        {
            var document = DocumentOf(documents, purchase.DocumentNumber);

            document.Purchase = purchase;
        }

        foreach (var source in received)
        {
            // The document that does not read stays out of the file: its
            // signature is the gate, the same way a purchase that cannot be
            // filed is left out.
            if (!source.DocumentDate.HasValue)
                continue;

            var document = DocumentOf(documents, source.DocumentNumber);

            document.Received = source;
        }

        var rows = new List<Sales606RowDto>();

        foreach (var document in documents.Values)
        {
            var row = ToRow(document, from, to);

            if (row is not null)
                rows.Add(row);
        }

        return rows
            .OrderBy(row => row.DocumentDate)
            .ThenBy(row => row.DocumentNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // The two records of one fiscal document: the purchase of the ERP and
    // the electronic invoice the taxpayer received. They are the same
    // document when they carry the same document number.
    private sealed class Document606
    {
        public Sales606SourceDto? Purchase { get; set; }

        public ReceivedEcf606SourceDto? Received { get; set; }
    }

    // The document of a document number, the one that is created when it is
    // seen for the first time.
    private static Document606 DocumentOf(Dictionary<string, Document606> documents, string? documentNumber)
    {
        var key = documentNumber?.Trim() ?? string.Empty;

        if (!documents.TryGetValue(key, out var document))
        {
            document = new Document606();
            documents[key] = document;
        }

        return document;
    }

    // The row of one fiscal document. The amounts and the ITBIS come from the
    // signed document when there is one (it is the truth about the
    // document) and the facts of the purchase (the kind of the purchase, the
    // form of payment and the date of the payment) come from the purchase
    // when there is one.
    private static Sales606RowDto? ToRow(Document606 document, DateOnly from, DateOnly to)
    {
        var received = document.Received;
        var purchase = document.Purchase;

        // The date of the document decides the period of the document: the
        // date of the signed document when there is one, the date of the
        // purchase otherwise.
        var documentDate = received?.DocumentDate ?? purchase?.DocumentDate;

        if (documentDate is null || documentDate < from || documentDate > to)
            return null;

        // A document that does not say how it was paid in the vocabulary of
        // the 606 and has no purchase of the ERP that carries the form of
        // payment stays out of the file: the twenty-third casilla would come
        // empty and one inexact line rejects the whole form.
        if (received is not null && CannotBeFiled(received, purchase is not null))
            return null;

        var items = received?.Items ?? purchase?.Items ?? [];

        // The electronic document can say that its amounts already include the
        // ITBIS (the "IndicadorMontoGravado"). The format asks for the amount
        // without taxes, so the base of the line is the amount divided by one
        // plus the rate, and the ITBIS is the rate of that base.
        if (received?.AmountsIncludeItbis == true)
            items = items.Select(BaseOf).ToList();

        var services = AmountOf(items, SupplyKind.Service);
        var goods = AmountOf(items, SupplyKind.Good);
        var supplierIdentification = received?.IssuerTaxId ?? purchase?.SupplierIdentification;

        return new Sales606RowDto(
            SupplierIdentification: supplierIdentification,
            IdentificationType: SupplierIdentificationType(supplierIdentification),
            // The electronic document does not carry the nature of the
            // purchase: the default of the model is that it forms part of
            // the cost of sale.
            PurchaseKind: ((int)(purchase?.PurchaseKind
                ?? PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale)).ToString(CultureInfo.InvariantCulture),
            DocumentNumber: received?.DocumentNumber ?? purchase?.DocumentNumber,
            // The document a note modifies: the purchase of the ERP is the
            // source when there is one, and the reference of the signed
            // document is the fallback.
            ModifiedDocumentNumber: purchase?.ModifiedDocumentNumber ?? received?.ModifiedDocumentNumber,
            DocumentDate: documentDate.Value,
            PaymentDate: purchase?.PaymentDate,
            ServicesAmount: services,
            GoodsAmount: goods,
            TotalAmount: services + goods,
            ItbisInvoiced: ItbisOf(items),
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
            // The form of payment: the purchase of the ERP is the source
            // when there is one (it is the accountant's own document), and the
            // "TipoPago" of the signed document is the fallback.
            PaymentMethod: purchase is not null
                ? ((int)purchase.PaymentMethod).ToString(CultureInfo.InvariantCulture)
                : PaymentMethodOf(received?.PaymentType));
    }

    // The form of payment of the 606 in the vocabulary of the signed
    // document: the document says how the purchase was paid in its
    // "TipoPago" and the format asks the same thing in its own seven values.
    // Only the two forms the DGII names in both vocabularies are carried
    // over; for the third one (the free document) nothing is invented.
    private static string? PaymentMethodOf(EcfPaymentType? paymentType) => paymentType switch
    {
        EcfPaymentType.Cash => ((int)PurchasePaymentMethod.Cash).ToString(CultureInfo.InvariantCulture),
        EcfPaymentType.Credit => ((int)PurchasePaymentMethod.CreditSale).ToString(CultureInfo.InvariantCulture),
        _ => null
    };

    // A received document that does not say how it was paid in the vocabulary
    // of the 606 and has no purchase of the ERP that carries the form of
    // payment cannot be filed: the twenty-third casilla would come empty and
    // one inexact line rejects the whole form.
    private static bool CannotBeFiled(ReceivedEcf606SourceDto received, bool hasPurchase)
        => !hasPurchase && PaymentMethodOf(received.PaymentType) is null;

    // The amount of the lines of a kind: the format splits the amount of the
    // purchase between the services (the eighth casilla) and the goods (the
    // ninth one).
    private static decimal AmountOf(IReadOnlyList<Sales606ItemSourceDto> items, SupplyKind kind)
        => items.Where(item => item.SupplyKind == kind).Sum(item => item.Subtotal);

    // The ITBIS of the purchase: the rate of every line times the amount of
    // the line, rounded at the line, the way the sale does it.
    private static decimal ItbisOf(IReadOnlyList<Sales606ItemSourceDto> items)
        => items.Sum(item => decimal.Round(item.Subtotal * EcfTaxRates.FractionOf(item.TaxCode), 2));

    // The base of a line whose amount already includes the ITBIS: the amount
    // divided by one plus the rate of the line.
    private static Sales606ItemSourceDto BaseOf(Sales606ItemSourceDto item)
    {
        var rate = EcfTaxRates.FractionOf(item.TaxCode);

        if (rate <= 0m)
            return item;

        return item with { Subtotal = decimal.Round(item.Subtotal / (1m + rate), 2) };
    }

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
