using System.Globalization;
using FluentAssertions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Mappers;
using Xunit;

namespace Volterp.Tests.Mappers;

// The file of the format 606 is a contract with the Office Virtual: the
// header of the format, then one line per fiscal document of a purchase, the
// twenty-three fields of the instructivo separated by pipes, the amounts with
// a point and the dates as eight digits.
public class Sales606TextWriterTests
{
    private const string Taxpayer = "101234563";
    private const int Year = 2026;
    private const int Month = 11;

    private static Sales606RowDto Row(
        string? supplierIdentification = "101234563",
        string identificationType = "1",
        string? purchaseKind = "9",
        string? documentNumber = "B0100000048",
        string? modifiedDocumentNumber = null,
        DateOnly? documentDate = null,
        DateOnly? paymentDate = null,
        decimal servicesAmount = 0m,
        decimal goodsAmount = 1000m,
        decimal itbisInvoiced = 180m,
        string? incomeTaxWithholdingType = null,
        string? paymentMethod = "1")
        => new(
            supplierIdentification,
            identificationType,
            purchaseKind,
            documentNumber,
            modifiedDocumentNumber,
            documentDate ?? new DateOnly(2026, 11, 15),
            paymentDate,
            servicesAmount,
            goodsAmount,
            servicesAmount + goodsAmount,
            itbisInvoiced,
            null, null, null, null, null,
            incomeTaxWithholdingType,
            null, null, null, null, null,
            paymentMethod);

    // The detail of the file is the second line: the first one is the header
    // of the format.
    private static string[] DetailFields(string text)
        => text.Split("\r\n")[1].Split(Sales606TextWriter.Delimiter);

    [Fact]
    public void Write_WithTheTaxpayerAndThePeriod_PutsTheHeaderOfTheFormatFirst()
    {
        // ACT
        var text = Sales606TextWriter.Write(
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
        var text = Sales606TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales606TextWriter.Delimiter)[2].Should().Be("1",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(2, "the header and one line per fiscal document.");
    }

    [Fact]
    public void Write_WithoutRows_PutsOnlyTheHeaderOfTheFormatWithZeroRecords()
    {
        // ACT
        var text = Sales606TextWriter.Write([], Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(1, "a month without purchases is a file with the header alone.");
        lines[0].Should().Be("101234563|202611|0",
            "the header carries the count of records of the file, and the file has none.");
    }

    [Fact]
    public void Write_WithThreeRows_PutsThreeInTheCountOfRecordsOfTheHeader()
    {
        // ACT
        var text = Sales606TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234"), Row(documentNumber: "B0100000049")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Split(Sales606TextWriter.Delimiter)[2].Should().Be("3",
            "the header carries the count of records of the file.");
        lines.Should().HaveCount(4, "the header and one line per fiscal document.");
    }

    [Fact]
    public void Write_WithARow_PutsTheTwentyThreeFieldsOfTheInstructivoInItsLine()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var fields = DetailFields(text);
        fields.Should().HaveCount(23, "the format has twenty-three columns in every line.");
        fields[0].Should().Be("101234563", "the identification of the supplier.");
        fields[1].Should().Be("1", "the type of the identification of the supplier.");
        fields[2].Should().Be("09", "the kind of goods and services bought.");
        fields[3].Should().Be("B0100000048", "the fiscal document of the purchase.");
        fields[4].Should().BeEmpty("a purchase that modifies nothing leaves its casilla empty.");
        fields[5].Should().Be("20261115", "the date of the document.");
        fields[6].Should().BeEmpty("a purchase that was not paid leaves the date of the payment empty.");
        fields[7].Should().Be("0.00", "the amount invoiced in services.");
        fields[8].Should().Be("1000.00", "the amount invoiced in goods.");
        fields[9].Should().Be("1000.00", "the total invoiced.");
        fields[10].Should().Be("180.00", "the ITBIS invoiced.");
        fields[22].Should().Be("01", "the form of payment.");
    }

    [Fact]
    public void Write_WithASupplierThatCarriesDashes_PutsOnlyItsDigits()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(supplierIdentification: "1-01-23456-3")], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[0].Should().Be("101234563");
    }

    // The taxpayer writes its RNC with dashes and the file cannot carry
    // them: the header of the format carries the digits only.
    [Fact]
    public void Write_WithATaxpayerThatCarriesDashes_PutsOnlyItsDigitsInTheHeader()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row()], "1-01-23456-3", Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines[0].Should().Be("101234563|202611|1",
            "the header of the format carries the taxpayer with its digits only.");
    }

    // A row with a value of its own in every casilla, so that two columns
    // that change place are caught: the file is a contract with the Office
    // Virtual and two columns swapped make it reject the form.
    private static Sales606RowDto RowWithADistinctValueInEveryCasilla() => new(
        SupplierIdentification: "101234563",
        IdentificationType: "1",
        PurchaseKind: "09",
        DocumentNumber: "B0100000048",
        ModifiedDocumentNumber: "B0100000047",
        DocumentDate: new DateOnly(2026, 11, 15),
        PaymentDate: new DateOnly(2026, 11, 20),
        ServicesAmount: 1.11m,
        GoodsAmount: 2.22m,
        TotalAmount: 3.33m,
        ItbisInvoiced: 4.44m,
        ItbisWithheld: 5.55m,
        ItbisSubjectToProportionality: 6.66m,
        ItbisTakenToCost: 7.77m,
        ItbisToAdvance: 8.88m,
        ItbisPerceivedInPurchases: 9.99m,
        IncomeTaxWithholdingType: "10",
        IncomeTaxWithheldAmount: 10.10m,
        IsrPerceivedInPurchases: 11.11m,
        SelectiveConsumptionTax: 12.12m,
        OtherTaxes: 13.13m,
        LegalTipAmount: 14.14m,
        PaymentMethod: "15");

    [Fact]
    public void Write_WithARowThatFillsEveryCasilla_PutsTheWholeLineInTheOrderOfTheInstructivo()
    {
        // ACT
        var text = Sales606TextWriter.Write([RowWithADistinctValueInEveryCasilla()], Taxpayer, Year, Month);

        // ASSERT
        text.Split("\r\n")[1].Should().Be(
            "101234563|1|09|B0100000048|B0100000047|20261115|20261120|1.11|2.22|3.33|4.44|5.55|6.66|7.77|8.88|9.99|10|10.10|11.11|12.12|13.13|14.14|15",
            "the twenty-three casillas of the instructivo go in its order, and two of them swapped make the Office Virtual reject the form.");
    }

    [Fact]
    public void Write_WithAModifiedDocument_PutsItInItsCasilla()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(modifiedDocumentNumber: "B0100000047")], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[4].Should().Be("B0100000047");
    }

    [Fact]
    public void Write_WithoutAPaymentDate_LeavesItsCasillaBlank()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(paymentDate: null)], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[6].Should().BeEmpty(
            "the instructivo says that a document that was not paid leaves the casilla in blank.");
    }

    [Fact]
    public void Write_WithAPaymentDate_PutsItInEightDigits()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(paymentDate: new DateOnly(2026, 11, 20))], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[6].Should().Be("20261120");
    }

    [Fact]
    public void Write_WithAGoodAndAService_PutsThemInTheirOwnCasillas()
    {
        // ACT
        var text = Sales606TextWriter.Write(
            [Row(servicesAmount: 250m, goodsAmount: 1000m)],
            Taxpayer, Year, Month);

        // ASSERT
        var fields = DetailFields(text);
        fields[7].Should().Be("250.00", "the amount invoiced in services.");
        fields[8].Should().Be("1000.00", "the amount invoiced in goods.");
    }

    [Fact]
    public void Write_WithTheAmounts_PutsTheSumOfTheGoodsAndTheServicesInTheTotal()
    {
        // ACT
        var text = Sales606TextWriter.Write(
            [Row(servicesAmount: 250.55m, goodsAmount: 1000.45m)],
            Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[9].Should().Be("1251.00",
            "the total invoiced is the sum of the goods and the services.");
    }

    [Fact]
    public void Write_WithTheColumnsTheDomainDoesNotCarry_PutsAZeroInThem()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row()], Taxpayer, Year, Month);

        // ASSERT
        var fields = DetailFields(text);
        fields[11].Should().Be("0.00", "the ITBIS withheld.");
        fields[12].Should().Be("0.00", "the ITBIS subject to proportionality.");
        fields[13].Should().Be("0.00", "the ITBIS taken to cost.");
        fields[14].Should().Be("0.00", "the ITBIS to advance.");
        fields[15].Should().Be("0.00", "the ITBIS perceived in purchases.");
        fields[17].Should().Be("0.00", "the amount of the income tax withheld.");
        fields[18].Should().Be("0.00", "the ISR perceived in purchases.");
        fields[19].Should().Be("0.00", "the selective consumption tax.");
        fields[20].Should().Be("0.00", "the other taxes and fees.");
        fields[21].Should().Be("0.00", "the legal tip.");
    }

    [Fact]
    public void Write_WithTheTypeOfTheWithholdingTheDomainDoesNotCarry_LeavesItsCasillaBlank()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(incomeTaxWithholdingType: null)], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[16].Should().BeEmpty(
            "the type of the withholding is a code and the format has no zero for it.");
    }

    [Fact]
    public void Write_WithTheTypeOfTheWithholding_PutsItWithTwoDigits()
    {
        // ACT
        var text = Sales606TextWriter.Write([Row(incomeTaxWithholdingType: "2")], Taxpayer, Year, Month);

        // ASSERT
        DetailFields(text)[16].Should().Be("02");
    }

    [Fact]
    public void Write_WithTwoRows_PutsOneLinePerDocument()
    {
        // ACT
        var text = Sales606TextWriter.Write(
            [Row(documentNumber: "B0100000048"), Row(documentNumber: "B0200001234")],
            Taxpayer, Year, Month);

        // ASSERT
        var lines = text.Split("\r\n");
        lines.Should().HaveCount(3, "the header and one line per fiscal document.");
        lines[2].Split(Sales606TextWriter.Delimiter)[3].Should().Be("B0200001234");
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
            var fields = DetailFields(Sales606TextWriter.Write([Row(goodsAmount: 1234567.89m)], Taxpayer, Year, Month));

            // ASSERT
            fields[8].Should().Be("1234567.89",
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
        var name = Sales606TextWriter.FileName("101234563", 2026, 11);

        // ASSERT
        name.Should().Be("DGII_F_606_101234563_202611.TXT");
    }

    [Fact]
    public void FileName_WithATaxpayerThatCarriesDashes_KeepsOnlyTheDigits()
    {
        // ACT
        var name = Sales606TextWriter.FileName("101-23456-3", 2026, 11);

        // ASSERT
        name.Should().Be("DGII_F_606_101234563_202611.TXT");
    }

    [Fact]
    public void TheLayout_CarriesTheEditionOfTheInstructivoItFollows()
    {
        // ASSERT
        Sales606TextWriter.LayoutVersion.Should().NotBeNullOrWhiteSpace(
            "the layout of the file is a contract with the Office Virtual: it has to say which edition it follows.");
    }

    [Fact]
    public void TheLayout_CarriesTheMaximumOfRecordsTheInstructivoAdmits()
    {
        // ASSERT
        Sales606TextWriter.MaxRecords.Should().Be(10_000,
            "the instructivo says that the number of records of the 606 cannot be greater than ten thousand.");
    }
}
