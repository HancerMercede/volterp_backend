using System.Globalization;
using FluentAssertions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Mappers;
using Volterp.Domain.Enums;
using Xunit;

namespace Volterp.Tests.Mappers;

// The file of the format 607 is a contract with the Office Virtual: one line
// per fiscal document, the twenty-three fields of the instructivo separated
// by pipes, the amounts with a point and the dates as eight digits.
public class Sales607TextWriterTests
{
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

    [Fact]
    public void Write_WithARow_PutsTheTwentyThreeFieldsOfTheInstructivoInItsLine()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row()]);

        // ASSERT
        var fields = text.Split(Sales607TextWriter.Delimiter);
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
        var text = Sales607TextWriter.Write([Row(modifiedDocumentNumber: "B0100000047")]);

        // ASSERT
        text.Split(Sales607TextWriter.Delimiter)[3].Should().Be("B0100000047");
    }

    [Fact]
    public void Write_WithARetentionDate_PutsItInEightDigits()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(retentionDate: new DateOnly(2026, 11, 20))]);

        // ASSERT
        text.Split(Sales607TextWriter.Delimiter)[6].Should().Be("20261120");
    }

    [Fact]
    public void Write_WithAFieldTheDomainDoesNotCarry_PutsAZeroInIt()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(cashAmount: null)]);

        // ASSERT
        text.Split(Sales607TextWriter.Delimiter)[16].Should().Be("0.00",
            "the Office Virtual wants a number in every column.");
    }

    [Fact]
    public void Write_WithTwoRows_PutsOneLinePerDocument()
    {
        // ACT
        var text = Sales607TextWriter.Write([Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234")]);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(2, "each line of the file is one fiscal document.");
        lines[1].Split(Sales607TextWriter.Delimiter)[2].Should().Be("B0200001234");
    }

    [Fact]
    public void Write_WithASale_KeepsTheSumOfThePaymentCasillasInTheTotalOfTheInvoice()
    {
        // ARRANGE
        var row = Row(invoicedAmount: 1000m, itbisInvoiced: 180m, cashAmount: 1180m);

        // ACT
        var fields = Sales607TextWriter.Write([row]).Split(Sales607TextWriter.Delimiter);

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
            var fields = Sales607TextWriter.Write([Row(invoicedAmount: 1234567.89m)])
                .Split(Sales607TextWriter.Delimiter);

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
