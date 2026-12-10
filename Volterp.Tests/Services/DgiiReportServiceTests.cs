using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class DgiiReportServiceTests
{
    // The two identifications the domain's own validator accepts: a company
    // RNC (nine digits with its check digit) and a citizen id (eleven digits).
    private const string CompanyRnc = "101234563";
    private const string CitizenId = "00100759932";

    private static readonly DateOnly DocumentDate = new(2026, 11, 15);

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IDgiiReportRepository> Reports) BuildUnitOfWork(
        params Sales607SourceDto[] sources)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();

        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);
        mockReports
            .Setup(r => r.GetSales607SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Sales607SourceDto>)sources.ToList());

        return (mockUnitOfWork, mockReports);
    }

    private static Sales607SourceDto Source(
        string documentNumber = "B0100000001",
        string? buyerIdentification = null,
        decimal invoicedAmount = 1000m,
        decimal itbisInvoiced = 180m,
        PaymentMethod paymentMethod = PaymentMethod.Cash,
        IncomeType incomeType = IncomeType.OperatingIncome,
        NormalFiscalDocumentType documentType = NormalFiscalDocumentType.FiscalCredit)
        => new(
            documentNumber,
            buyerIdentification,
            "Cliente de prueba",
            null,
            DocumentDate,
            invoicedAmount,
            itbisInvoiced,
            paymentMethod,
            incomeType,
            invoicedAmount + itbisInvoiced,
            documentType);

    private static Sales607MonthDto Month(Either<Error, Sales607MonthDto> result)
        => ((Either<Error, Sales607MonthDto>.Right)result).Value;

    [Fact]
    public async Task GetSales607RowsAsync_WithASale_ReturnsOneRowPerFiscalDocument()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source("B0100000001", CompanyRnc, 1000m, 180m));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales607MonthDto>.Right>();
        var month = Month(result);
        month.Rows.Should().HaveCount(1);
        var row = month.Rows[0];
        row.DocumentNumber.Should().Be("B0100000001");
        row.BuyerIdentification.Should().Be(CompanyRnc);
        row.DocumentDate.Should().Be(DocumentDate);
        row.InvoicedAmount.Should().Be(1000m);
        row.ItbisInvoiced.Should().Be(180m);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithACompanyRnc_SaysTheIdentificationTypeIsOne()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: CompanyRnc));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Month(result).Rows[0].IdentificationType.Should().Be("1");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithACitizenId_SaysTheIdentificationTypeIsTwo()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: CitizenId));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Month(result).Rows[0].IdentificationType.Should().Be("2");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAnIdentificationThatIsNeitherRncNorCitizenId_SaysTheIdentificationTypeIsThree()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: "X-1234567"));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Month(result).Rows[0].IdentificationType.Should().Be("3",
            "the format reserves the third type for a passport or another tax identification.");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithoutABuyer_SaysTheIdentificationTypeIsThree()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: null));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Month(result).Rows[0].IdentificationType.Should().Be("3",
            "a sale to a final consumer has no identification, and the format puts it in the third type.");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAMonthOutsideTheYear_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 13, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales607MonthDto>.Left>();
        var error = ((Either<Error, Sales607MonthDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportPeriodInvalidMessage);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAYearOutsideTheYear_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(0, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales607MonthDto>.Left>();
        var error = ((Either<Error, Sales607MonthDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportPeriodInvalidMessage);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAMonth_AsksTheRepositoryForTheWholeMonth()
    {
        // ARRANGE
        var (mockUnitOfWork, mockReports) = BuildUnitOfWork();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        mockReports.Verify(r => r.GetSales607SourcesAsync(
            Guid7TestValues.CompanyA,
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 30),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAnIncomeType_SaysItsCodeInTheIncomeCasilla()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: CompanyRnc, incomeType: IncomeType.RentalsIncome));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Month(result).Rows[0].IncomeType.Should().Be("4",
            "the format wants the code of the type of income, and the value of the enum is that code.");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAPaymentMethod_PutsTheTotalInItsCasillaAndLeavesTheOthersEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: CompanyRnc, paymentMethod: PaymentMethod.DebitCreditCard));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Month(result).Rows[0];
        row.DebitCreditCardAmount.Should().Be(1180m,
            "the amounts of the payment casillas include the taxes, so the sum is the total of the invoice.");
        row.CashAmount.Should().BeNull();
        row.ChequeTransferDepositAmount.Should().BeNull();
        row.CreditSaleAmount.Should().BeNull();
        row.GiftVoucherAmount.Should().BeNull();
        row.BarterAmount.Should().BeNull();
        row.OtherSaleFormsAmount.Should().BeNull();
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithASale_LeavesTheFieldsTheDomainDoesNotCarryEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source(buyerIdentification: CompanyRnc));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Month(result).Rows[0];
        row.RetentionDate.Should().BeNull();
        row.ItbisWithheld.Should().BeNull();
        row.ItbisPerceived.Should().BeNull();
        row.IncomeTaxWithheld.Should().BeNull();
        row.IsrPerceived.Should().BeNull();
        row.SelectiveConsumptionTax.Should().BeNull();
        row.OtherTaxes.Should().BeNull();
        row.LegalTipAmount.Should().BeNull();
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAConsumptionSaleBelowTheThreshold_LeavesItOutOfTheDetailAndCountsItInTheSummary()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            Source("B0200000001", null, 1000m, 180m, documentType: NormalFiscalDocumentType.Consumer));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var month = Month(result);
        month.Rows.Should().BeEmpty(
            "a consumption invoice below the threshold does not go in the detail: it goes in the summary.");
        month.Consumption.Count.Should().Be(1);
        month.Consumption.TotalAmount.Should().Be(1180m);
        month.Consumption.ItbisInvoiced.Should().Be(180m,
            "the module of the consumption asks for the ITBIS too.");
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithAConsumptionSaleFromTheThreshold_LeavesItInTheDetail()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            Source("B0200000002", CompanyRnc, 250000m, 45000m, documentType: NormalFiscalDocumentType.Consumer));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var month = Month(result);
        month.Rows.Should().HaveCount(1);
        month.Consumption.Count.Should().Be(0);
        month.Consumption.TotalAmount.Should().Be(0m);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithACreditFiscalSale_LeavesItInTheDetailEvenBelowTheThreshold()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            Source("B0100000003", CompanyRnc, 1000m, 180m, documentType: NormalFiscalDocumentType.FiscalCredit));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var month = Month(result);
        month.Rows.Should().HaveCount(1,
            "the credit fiscal always names its buyer, so it always goes in the detail.");
        month.Consumption.Count.Should().Be(0);
    }

    [Fact]
    public async Task GetSales607TextAsync_WithAMonth_ReturnsTheFileTheOfficeVirtualExpects()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source("B0100000001", CompanyRnc));
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales607TextDto>.Right>();
        var file = ((Either<Error, Sales607TextDto>.Right)result).Value;
        file.FileName.Should().Be("DGII_F_607_101234563_202611.TXT");
        var lines = file.Content.Split("\r\n");
        lines.Should().HaveCount(2);
        lines[0].Should().Be("101234563|202611|1",
            "the file opens with the header of the format: the taxpayer, the period and the count of records.");
        lines[1].Split('|').Should().HaveCount(23);
    }

    [Fact]
    public async Task GetSales607TextAsync_WithACompanyWithoutAnRnc_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(Source("B0100000001", CompanyRnc));
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = string.Empty });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales607TextDto>.Left>();
        var error = ((Either<Error, Sales607TextDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportTaxpayerRncRequiredMessage);
    }

    [Fact]
    public async Task GetSales608TextAsync_WithAMonth_ReturnsTheFileOfTheAnnulledDocuments()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();
        var mockCompanies = new Mock<ICompanyRepository>();

        mockReports.Setup(r => r.GetSales608SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Sales608SourceDto>
            {
                new("B0100000048", new DateOnly(2026, 11, 15), AnnulmentType.ProductReturn)
            });
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });
        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales608TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales608TextDto>.Right>();
        var file = ((Either<Error, Sales608TextDto>.Right)result).Value;
        file.FileName.Should().Be("DGII_F_608_101234563_202611.TXT");
        var lines = file.Content.Split("\r\n");
        lines.Should().HaveCount(2);
        lines[0].Should().Be("101234563|202611|1",
            "the file opens with the header of the format: the taxpayer, the period and the count of records.");
        lines[1].Split('|').Should().HaveCount(3);
    }

    [Fact]
    public async Task GetSales607RowsAsync_WithoutConsumptionSales_SummarisesZero()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales607RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var month = Month(result);
        month.Rows.Should().BeEmpty();
        month.Consumption.Count.Should().Be(0);
        month.Consumption.TotalAmount.Should().Be(0m);
    }
}
