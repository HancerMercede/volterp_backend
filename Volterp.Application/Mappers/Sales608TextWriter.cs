using System.Globalization;
using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Application.Mappers;

// The file of the format 608: the header of the format, then one line per
// annulled document, the three fields of the instructivo separated by pipes.
//
// The layout of the file is a contract with the Office Virtual, so it lives
// here, in one place, and it carries the edition of the instructivo it
// follows.
public static class Sales608TextWriter
{
    /// <summary>The edition of the instructivo this layout follows.</summary>
    public const string LayoutVersion = "DGII-608-INSTRUCTIVO-2026-03";

    public const string Delimiter = "|";
    public const string LineSeparator = "\r\n";
    public const string DateFormat = "yyyyMMdd";
    public const string CodeFormat = "00";

    /// <summary>The file the Office Virtual expects: the taxpayer and the period travel in the name.</summary>
    public static string FileName(string taxpayerIdentification, int year, int month)
        => $"DGII_F_608_{Digits(taxpayerIdentification)}_{year:0000}{month:00}.TXT";

    // The file opens with the header of the format: the identification of
    // the taxpayer, the period it reports and the count of records it
    // carries. The header travels with the taxpayer and the period because
    // they are facts of the filing, not of the rows.
    public static string Write(IEnumerable<Sales608RowDto> rows, string taxpayerIdentification, int year, int month)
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

    private static string LineOf(Sales608RowDto row) => string.Join(Delimiter,
    [
        row.DocumentNumber,
        row.DocumentDate.ToString(DateFormat, CultureInfo.InvariantCulture),
        row.AnnulmentType.PadLeft(2, '0')
    ]);

    private static string Digits(string? identification)
        => identification is null ? string.Empty : new string(identification.Where(char.IsAsciiDigit).ToArray());
}
