using System.Globalization;
using FluentAssertions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Mappers;
using Volterp.Domain.Enums;
using Xunit;

namespace Volterp.Tests.Mappers;

// The file of the format 607 is a contract with the Office Virtual: the
// header of the format, then one line per fiscal document, the
// twenty-three fields of the instructivo separated by pipes, the amounts with
// a point and the dates as eight digits.
public class Sales607TextWriterTests
{
    private const string Taxpayer = "101234563";
    private const int Year = 2026;
    private const int Month = 11;

    private static Sales607RowDto Row(
        string? buyerIdentification = "101234563",
        string identificationType = "1",
        string documentNumber = "B0100000048",
        string? modifiedDocumentNumber = null,
        string? incomeType = "1",
        DateOnly? documentDate = null,
        DateOnly? retentionDate = null,
        decimal invoicedAmount = 25000m,
        decimal itbisInvoiced = 4500m,
        decimal? cashAmount = 29500m)
        => new(
            buyerIdentification,
            identificationType,
            documentNumber,
            modifiedDocumentNumber,
            incomeType,
            documentDate ?? new DateOnly(2026, 11, 15),
            retentionDate,
            invoicedAmount,
            itbisInvoiced,
            null, null, null, null, null, null, null,
            cashAmount, null, null, null, null, null, null);

    // The detail of the file is the second line: the first one is the header
    // of the format.
    private static string[] DetailFields(string text)
        => text.Split("\r\n")[1].Split(Sales607TextWriter.Delimiter);

    [Fact]
    public void Write_WithTheTaxpayerAndThePeriod_PutsTheHeaderOfTheFormatFirst()
    {
        // ACT
        var text = Sales607TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Should().Be("101234563|202611|2",
            "the format asks for a header with the taxpayer, the period and the count of records.");
    }

    [Fact]
    public void Write_WithTheRowsOfThePeriod_PutsTheCountOfRecordsOfTheHeaderInTheNumberOfDetailRows()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales607TextWriter.Delimiter)[2].Should().Be("1",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(2, "the header and one line per fiscal document.");
    }

    [Fact]
    public void Write_WithoutRows_PutsOnlyTheHeaderOfTheFormatWithZeroRecords()
    {
        // ACT
        var text = Sales607TextWriter.Write([], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(1, "a month without sales is a file with the header alone.");
        lines[0].Should().Be("101234563|202611|0",
            "the header carries the count of records of the file, and the file has none.");
    }

    [Fact]
    public void Write_WithThreeRows_PutsThreeInTheCountOfRecordsOfTheHeader()
    {
        // ACT
        var text = Sales607TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234"), Row(documentNumber: "B0100000049")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales607TextWriter.Delimiter)[2].Should().Be("3",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(4, "the header and one line per fiscal document.");
    }

    [Fact]
    public void Write_WithARow_PutsTheTwentyThreeFieldsOfTheInstructivoInItsLine()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var fields = DetailFields(text);
        fields.Should().HaveCount(23, "the format has twenty-three columns in every line.");
        fields[0].Should().Be("101234563");
        fields[1].Should().Be("1");
        fields[2].Should().Be("B0100000048");
        fields[3].Should().BeEmpty();
        fields[4].Should().Be("01");
        fields[5].Should().Be("20261115");
        fields[6].Should().BeEmpty();
        fields[7].Should().Be("25000.00");
        fields[8].Should().Be("4500.00");
        fields[16].Should().Be("29500.00");
        fields[17].Should().Be("0.00");
    }

    [Fact]
    public void Write_WithAModifiedDocument_PutsItInItsCasilla()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(modifiedDocumentNumber: "B0100000047")], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[3].Should().Be("B0100000047");
    }

    [Fact]
    public void Write_WithARetentionDate_PutsItInEightDigits()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(retentionDate: new DateOnly(2026, 11, 20))], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[6].Should().Be("20261120");
    }

    [Fact]
    public void Write_WithAFieldTheDomainDoesNotCarry_PutsAZeroInIt()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(cashAmount: null)], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[16].Should().Be("0.00",
            "the Office Virtual wants a number in every column.");
    }

    [Fact]
    public void Write_WithTwoRows_PutsOneLinePerDocument()
    {
        // ACT
        var text = Sales607TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(3, "the header and one line per fiscal document.");
        lines[2].Split(Sales607TextWriter.Delimiter)[2].Should().Be("B0200001234");
    }

    [Fact]
    public void Write_WithASale_KeepsTheSumOfThePaymentCasillasInTheTotalOfTheInvoice()
    {
        // ARRANGE
        var row = Row(invoicedAmount: 1000m, itbisInvoiced: 180m, cashAmount: 1180m);

        // ACT
        var fields = DetailFields(Sales607TextWriter.Write([row], Taxpayer, Year, Month));

        // ASSERT
        var payment = fields.Skip(16)
            .Select(field => decimal.Parse(field, CultureInfo.InvariantCulture))
            .Sum();

        payment.Should().Be(1180m,
            "the format says the sum of the payment casillas is the total of the invoice.");
    }

    [Fact]
    public void Write_WhenTheMachineSpeaksSpanish_KeepsThePointAsTheDecimalSeparator()
    {
        // ARRANGE
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-DO");

            // ACT
            var fields = DetailFields(Sales607TextWriter.Write([Row(invoicedAmount: 1234567.89m)], Taxpayer, Year, Month));

            // ASSERT
            fields[7].Should().Be("1234567.89",
                "the Office Virtual refuses a line whose amount carries a comma.");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void FileName_WithTheTaxpayerAndTheMonth_UsesTheNameTheOfficeVirtualExpects()
    {
        // ACT
        var name = Sales607TextWriter.FileName("101234563", 2026, 11);

        // ASSERT
        name.Should().Be("DGII_F_607_101234563_202611.TXT");
    }

    [Fact]
    public void FileName_WithATaxpayerThatCarriesDashes_KeepsOnlyTheDigits()
    {
        // ACT
        var name = Sales607TextWriter.FileName("101-23456-3", 2026, 11);

        // ASSERT
        name.Should().Be("DGII_F_607_101234563_202611.TXT");
    }

    [Fact]
    public void TheLayout_CarriesTheEditionOfTheInstructivoItFollows()
    {
        // ASSERT
        Sales607TextWriter.LayoutVersion.Should().NotBeNullOrWhiteSpace(
            "the layout of the file is a contract with the Office Virtual: it has to say which edition it follows.");
    }
}
