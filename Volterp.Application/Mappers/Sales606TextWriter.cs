using System.Globalization;
using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Application.Mappers;

// The file of the format 606: the header of the format, then one line per
// fiscal document of a purchase, the twenty-three fields of the instructivo
// separated by pipes.
//
// The layout of the file is a contract with the Office Virtual, so it lives
// here, in one place, and it carries the edition of the instructivo it
// follows. The instructivo states the fields; the shape of the file comes
// from the tool the DGII publishes, and when that tool is downloaded the
// difference is corrected here.
public static class Sales606TextWriter
{
    /// <summary>The edition of the instructivo this layout follows.</summary>
    public const string LayoutVersion = "DGII-606-INSTRUCTIVO-2026-02";

    /// <summary>
    /// The records the instructivo admits in a 606: the number of records
    /// cannot be greater than ten thousand.
    /// </summary>
    public const int MaxRecords = 10_000;

    /// <summary>
    /// The message the service reports when the month has more purchases than
    /// the format admits. It lives here, next to the maximum it guards,
    /// because the layout of the file is the contract that carries it.
    /// </summary>
    public const string MaxRecordsExceededMessage =
        "The format 606 admits at most 10000 records in a month: the month has more purchases than the format accepts.";

    public const string Delimiter = "|";
    public const string LineSeparator = "\r\n";
    public const string DateFormat = "yyyyMMdd";
    public const string AmountFormat = "0.00";
    public const string CodeFormat = "00";

    /// <summary>The file the Office Virtual expects: the taxpayer and the period travel in the name.</summary>
    public static string FileName(string taxpayerIdentification, int year, int month)
        => $"DGII_F_606_{Digits(taxpayerIdentification)}_{year:0000}{month:00}.TXT";

    // The file opens with the header of the format: the identification of
    // the taxpayer, the period it reports and the count of records it
    // carries. The header travels with the taxpayer and the period because
    // they are facts of the filing, not of the rows.
    public static string Write(IEnumerable<Sales606RowDto> rows, string taxpayerIdentification, int year, int month)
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

    // The twenty-three fields of the instructivo, in its order: the facts of
    // the document, the amounts that the lines split, and the withholdings
    // and the other taxes that the domain does not carry.
    private static string LineOf(Sales606RowDto row) => string.Join(Delimiter,
    [
        Digits(row.SupplierIdentification),
        row.IdentificationType,
        Code(row.PurchaseKind),
        row.DocumentNumber ?? string.Empty,
        row.ModifiedDocumentNumber ?? string.Empty,
        Date(row.DocumentDate),
        Date(row.PaymentDate),
        Amount(row.ServicesAmount),
        Amount(row.GoodsAmount),
        Amount(row.TotalAmount),
        Amount(row.ItbisInvoiced),
        Amount(row.ItbisWithheld),
        Amount(row.ItbisSubjectToProportionality),
        Amount(row.ItbisTakenToCost),
        Amount(row.ItbisToAdvance),
        Amount(row.ItbisPerceivedInPurchases),
        Code(row.IncomeTaxWithholdingType),
        Amount(row.IncomeTaxWithheldAmount),
        Amount(row.IsrPerceivedInPurchases),
        Amount(row.SelectiveConsumptionTax),
        Amount(row.OtherTaxes),
        Amount(row.LegalTipAmount),
        Code(row.PaymentMethod)
    ]);

    // A field the format asks for and the domain does not carry is a zero in
    // the file: the Office Virtual wants a number in every column. The point
    // is the decimal separator, whatever the machine speaks.
    private static string Amount(decimal? amount)
        => (amount ?? 0m).ToString(AmountFormat, CultureInfo.InvariantCulture);

    private static string Date(DateOnly? date)
        => date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? string.Empty;

    // A code the domain does not carry is empty in the file: the format has
    // no zero for a code, and the type of a withholding that was not made is
    // not a withholding.
    private static string Code(string? code)
        => code?.PadLeft(CodeFormat.Length, '0') ?? string.Empty;

    private static string Digits(string? identification)
        => identification is null ? string.Empty : new string(identification.Where(char.IsAsciiDigit).ToArray());
}
