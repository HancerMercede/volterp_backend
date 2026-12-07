using FluentAssertions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Mappers;
using Xunit;

namespace Volterp.Tests.Mappers;

// The file of the format 608: one line per annulled document, with the number
// of the document, the day it was issued and the type of the annulment.
public class Sales608TextWriterTests
{
    private static Sales608RowDto Row(
        string documentNumber = "B0100000048",
        DateOnly? documentDate = null,
        string annulmentType = "6")
        => new(documentNumber, documentDate ?? new DateOnly(2026, 11, 15), annulmentType);

    [Fact]
    public void Write_WithARow_PutsTheThreeFieldsOfTheInstructivoInItsLine()
    {
        // ACT
        var text = Sales608TextWriter.Write([Row()]);

        // ASSERT
        var fields = text.Split(Sales608TextWriter.Delimiter);
        fields.Should().HaveCount(3, "the format has three columns in every line.");
        fields[0].Should().Be("B0100000048");
        fields[1].Should().Be("20261115");
        fields[2].Should().Be("06");
    }

    [Fact]
    public void Write_WithTwoRows_PutsOneLinePerDocument()
    {
        // ACT
        var text = Sales608TextWriter.Write([Row(documentNumber: "B0100000048"), Row(documentNumber: "B0100000049")]);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(2, "each line of the file is one annulled document.");
        lines[1].Split(Sales608TextWriter.Delimiter)[0].Should().Be("B0100000049");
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
