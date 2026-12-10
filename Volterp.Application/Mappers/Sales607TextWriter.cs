using System.Globalization;
using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Application.Mappers;

// The file of the format 607: the header of the format, then one line per
// fiscal document, the twenty-three fields of the instructivo separated by
// pipes.
//
// The layout of the file is a contract with the Office Virtual, so it lives
// here, in one place, and it carries the edition of the instructivo it
// follows. The instructivo states the fields; the shape of the file comes
// from the tool the DGII publishes, and when that tool is downloaded the
// difference is corrected here.
public static class Sales607TextWriter
{
    /// <summary>The edition of the instructivo this layout follows.</summary>
    public const string LayoutVersion = "DGII-607-INSTRUCTIVO-2025-12";

    public const string Delimiter = "|";
    public const string LineSeparator = "\r\n";
    public const string DateFormat = "yyyyMMdd";
    public const string AmountFormat = "0.00";
    public const string CodeFormat = "00";

    /// <summary>The file the Office Virtual expects: the taxpayer and the period travel in the name.</summary>
    public static string FileName(string taxpayerIdentification, int year, int month)
        => $"DGII_F_607_{Digits(taxpayerIdentification)}_{year:0000}{month:00}.TXT";

    // The file opens with the header of the format: the identification of
    // the taxpayer, the period it reports and the count of records it
    // carries. The header travels with the taxpayer and the period because
    // they are facts of the filing, not of the rows.
    public static string Write(IEnumerable<Sales607RowDto> rows, string taxpayerIdentification, int year, int month)
    {
        var lines = rows.Select(LineOf).ToList();

        return string.Join(LineSeparator,
            new[] { Header(taxpayerIdentification, year, month, lines.Count) }.Concat(lines));
    }

    // The header of the format: the same delimiter of the detail lines, the
    // taxpayer with its digits only and the period as the instructivo asks
    // it (AAAAMM).
    private static string Header(string taxpayerIdentification, int year, int month, int recordCount)
        => string.Join(Delimiter,
    [
        Digits(taxpayerIdentification),
        Period(year, month),
        recordCount.ToString(CultureInfo.InvariantCulture)
    ]);

    private static string Period(int year, int month)
        => year.ToString("0000", CultureInfo.InvariantCulture)
            + month.ToString("00", CultureInfo.InvariantCulture);

    private static string LineOf(Sales607RowDto row) => string.Join(Delimiter,
    [
        Digits(row.BuyerIdentification),
        row.IdentificationType,
        row.DocumentNumber,
        row.ModifiedDocumentNumber ?? string.Empty,
        Code(row.IncomeType),
        Date(row.DocumentDate),
        Date(row.RetentionDate),
        Amount(row.InvoicedAmount),
        Amount(row.ItbisInvoiced),
        Amount(row.ItbisWithheld),
        Amount(row.ItbisPerceived),
        Amount(row.IncomeTaxWithheld),
        Amount(row.IsrPerceived),
        Amount(row.SelectiveConsumptionTax),
        Amount(row.OtherTaxes),
        Amount(row.LegalTipAmount),
        Amount(row.CashAmount),
        Amount(row.ChequeTransferDepositAmount),
        Amount(row.DebitCreditCardAmount),
        Amount(row.CreditSaleAmount),
        Amount(row.GiftVoucherAmount),
        Amount(row.BarterAmount),
        Amount(row.OtherSaleFormsAmount)
    ]);

    // A field the format asks for and the domain does not carry is a zero in
    // the file: the Office Virtual wants a number in every column. The point
    // is the decimal separator, whatever the machine speaks.
    private static string Amount(decimal? amount)
        => (amount ?? 0m).ToString(AmountFormat, CultureInfo.InvariantCulture);

    private static string Date(DateOnly? date)
        => date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Code(string? code)
        => code?.PadLeft(CodeFormat.Length, '0') ?? string.Empty;

    private static string Digits(string? identification)
        => identification is null ? string.Empty : new string(identification.Where(char.IsAsciiDigit).ToArray());
}
