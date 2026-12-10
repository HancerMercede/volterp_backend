using FluentAssertions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Mappers;
using Xunit;

namespace Volterp.Tests.Mappers;

// The file of the format 608: the header of the format, then one line per
// annulled document, with the number of the document, the day it was issued
// and the type of the annulment.
public class Sales608TextWriterTests
{
    private const string Taxpayer = "101234563";
    private const int Year = 2026;
    private const int Month = 11;

    private static Sales608RowDto Row(
        string documentNumber = "B0100000048",
        DateOnly? documentDate = null,
        string annulmentType = "6")
        => new(documentNumber, documentDate ?? new DateOnly(2026, 11, 15), annulmentType);

    // The detail of the file is the second line: the first one is the header
    // of the format.
    private static string[] DetailFields(string text)
        => text.Split("\r\n")[1].Split(Sales608TextWriter.Delimiter);

    [Fact]
    public void Write_WithTheTaxpayerAndThePeriod_PutsTheHeaderOfTheFormatFirst()
    {
        // ACT
        var text = Sales608TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0100000049")],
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
        var text = Sales608TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales608TextWriter.Delimiter)[2].Should().Be("1",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(2, "the header and one line per annulled document.");
    }

    [Fact]
    public void Write_WithoutRows_PutsOnlyTheHeaderOfTheFormatWithZeroRecords()
    {
        // ACT
        var text = Sales608TextWriter.Write([], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(1, "a month without annulments is a file with the header alone.");
        lines[0].Should().Be("101234563|202611|0",
            "the header carries the count of records of the file, and the file has none.");
    }

    [Fact]
    public void Write_WithThreeRows_PutsThreeInTheCountOfRecordsOfTheHeader()
    {
        // ACT
        var text = Sales608TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0100000049"), Row(documentNumber: "B0200001234")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales608TextWriter.Delimiter)[2].Should().Be("3",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(4, "the header and one line per annulled document.");
    }

    [Fact]
    public void Write_WithARow_PutsTheThreeFieldsOfTheInstructivoInItsLine()
    {
        // ACT
        var text = Sales608TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var fields = DetailFields(text);
        fields.Should().HaveCount(3, "the format has three columns in every line.");
        fields[0].Should().Be("B0100000048");
        fields[1].Should().Be("20261115");
        fields[2].Should().Be("06");
    }

    [Fact]
    public void Write_WithTwoRows_PutsOneLinePerDocument()
    {
        // ACT
        var text = Sales608TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0100000049")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(3, "the header and one line per annulled document.");
        lines[2].Split(Sales608TextWriter.Delimiter)[0].Should().Be("B0100000049");
    }

    [Fact]
    public void FileName_WithTheTaxpayerAndTheMonth_UsesTheNameTheOfficeVirtualExpects()
    {
        // ACT
        var name = Sales608TextWriter.FileName("101234563", 2026, 11);

        // ASSERT
        name.Should().Be("DGII_F_608_101234563_202611.TXT");
    }

    [Fact]
    public void TheLayout_CarriesTheEditionOfTheInstructivoItFollows()
    {
        // ASSERT
        Sales608TextWriter.LayoutVersion.Should().NotBeNullOrWhiteSpace(
            "the layout of the file is a contract with the Office Virtual: it has to say which edition it follows.");
    }
}
