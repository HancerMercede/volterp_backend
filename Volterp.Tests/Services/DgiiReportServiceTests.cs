using EitherWay;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Mappers;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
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

    // The facts of a purchase of the 606, as the reader brings them: the
    // facts of the document and the lines that split the amount.
    private static Sales606SourceDto Purchase(
        string? supplierIdentification = CompanyRnc,
        PurchaseKind purchaseKind = PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale,
        string? documentNumber = "B0100000001",
        string? modifiedDocumentNumber = null,
        DateOnly? documentDate = null,
        DateOnly? paymentDate = null,
        PurchasePaymentMethod paymentMethod = PurchasePaymentMethod.Cash,
        params Sales606ItemSourceDto[] items)
        => new(
            supplierIdentification,
            purchaseKind,
            documentNumber,
            modifiedDocumentNumber,
            documentDate ?? DocumentDate,
            paymentDate,
            paymentMethod,
            items.Length > 0
                ? items
                : [new Sales606ItemSourceDto(1000m, SupplyKind.Good, TaxCode.ItbisTasa1)]);

    private static Sales606ItemSourceDto Line(
        decimal subtotal,
        SupplyKind supplyKind = SupplyKind.Good,
        TaxCode taxCode = TaxCode.ItbisTasa1)
        => new(subtotal, supplyKind, taxCode);

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IDgiiReportRepository> Reports) BuildUnitOfWorkWithPurchases(
        params Sales606SourceDto[] sources)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();

        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);
        mockReports
            .Setup(r => r.GetSales606SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Sales606SourceDto>)sources.ToList());

        return (mockUnitOfWork, mockReports);
    }

    private static IReadOnlyList<Sales606RowDto> Purchases(Either<Error, IReadOnlyList<Sales606RowDto>> result)
        => ((Either<Error, IReadOnlyList<Sales606RowDto>>.Right)result).Value;

    [Fact]
    public async Task GetSales606RowsAsync_WithAPurchase_ReturnsOneRowPerPurchase()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(
            Purchase(documentNumber: "B0100000001", paymentDate: new DateOnly(2026, 11, 20)));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, IReadOnlyList<Sales606RowDto>>.Right>();
        var rows = Purchases(result);
        rows.Should().HaveCount(1);
        var row = rows[0];
        row.SupplierIdentification.Should().Be(CompanyRnc);
        row.DocumentNumber.Should().Be("B0100000001");
        row.DocumentDate.Should().Be(DocumentDate);
        row.PaymentDate.Should().Be(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithACompanyRnc_SaysTheIdentificationTypeIsOne()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase(supplierIdentification: CompanyRnc));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].IdentificationType.Should().Be("1");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithACitizenId_SaysTheIdentificationTypeIsTwo()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase(supplierIdentification: CitizenId));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].IdentificationType.Should().Be("2");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAPurchase_SaysTheKindOfGoodsAndServicesInItsCasilla()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(
            Purchase(purchaseKind: PurchaseKind.Rentals));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].PurchaseKind.Should().Be("3",
            "the format wants the code of the kind of goods and services, and the value of the enum is that code.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAServiceLineAndAGoodLine_SplitsTheAmountBetweenThem()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase(
            items:
            [
                Line(250m, SupplyKind.Service),
                Line(1000m, SupplyKind.Good)
            ]));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Purchases(result)[0];
        row.ServicesAmount.Should().Be(250m,
            "the amount of the services is the sum of the lines that are services.");
        row.GoodsAmount.Should().Be(1000m,
            "the amount of the goods is the sum of the lines that are goods.");
        row.TotalAmount.Should().Be(1250m, "the total is the goods plus the services.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithTheLines_RoundsTheItbisOfEveryLineLikeTheSaleDoes()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase(
            items:
            [
                Line(7.77m, SupplyKind.Good, TaxCode.ItbisTasa2),
                Line(7.77m, SupplyKind.Good, TaxCode.ItbisTasa2),
                Line(7.77m, SupplyKind.Good, TaxCode.ItbisTasa2)
            ]));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].ItbisInvoiced.Should().Be(3.72m,
            "the rate of every line is applied to the amount of the line and rounded there, as the sale does.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithoutAPaymentDate_LeavesItsCasillaEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase(paymentDate: null));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].PaymentDate.Should().BeNull(
            "a document that was not paid leaves the date of the payment empty.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAPurchase_LeavesTheColumnsTheDomainDoesNotCarryEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase());
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Purchases(result)[0];
        row.ItbisWithheld.Should().BeNull();
        row.ItbisSubjectToProportionality.Should().BeNull();
        row.ItbisTakenToCost.Should().BeNull();
        row.ItbisToAdvance.Should().BeNull();
        row.ItbisPerceivedInPurchases.Should().BeNull();
        row.IncomeTaxWithholdingType.Should().BeNull();
        row.IncomeTaxWithheldAmount.Should().BeNull();
        row.IsrPerceivedInPurchases.Should().BeNull();
        row.SelectiveConsumptionTax.Should().BeNull();
        row.OtherTaxes.Should().BeNull();
        row.LegalTipAmount.Should().BeNull();
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAMonthOutsideTheYear_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 13, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, IReadOnlyList<Sales606RowDto>>.Left>();
        var error = ((Either<Error, IReadOnlyList<Sales606RowDto>>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportPeriodInvalidMessage);
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAMonth_AsksTheRepositoryForTheWholeMonth()
    {
        // ARRANGE
        var (mockUnitOfWork, mockReports) = BuildUnitOfWorkWithPurchases();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        mockReports.Verify(r => r.GetSales606SourcesAsync(
            Guid7TestValues.CompanyA,
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 30),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAMonth_ReturnsTheFileTheOfficeVirtualExpects()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase());
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var file = ((Either<Error, Sales606TextDto>.Right)result).Value;
        file.FileName.Should().Be("DGII_F_606_101234563_202611.TXT");
        var lines = file.Content.Split("\r\n");
        lines.Should().HaveCount(2);
        lines[0].Should().Be("101234563|202611|1",
            "the file opens with the header of the format: the taxpayer, the period and the count of records.");
        lines[1].Split('|').Should().HaveCount(23);
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAPurchaseWithoutAnNcf_LeavesItOutOfTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            SeededPurchase(companyId, "C-1", ncf: null),
            SeededPurchase(companyId, "C-2"));

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the only purchase that can be filed.");
        lines[1].Split('|')[3].Should().Be("B0100000001",
            "a purchase without a fiscal document would produce a line that the Office Virtual refuses, and one inexact line rejects the whole file.");
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAPurchaseWithoutTheIdentificationOfItsSupplier_LeavesItOutOfTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            SeededPurchase(companyId, "C-1", supplierTaxId: null),
            SeededPurchase(companyId, "C-2"));

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the only purchase that can be filed.");
        lines[1].Split('|')[0].Should().Be("130862346",
            "a purchase without the identification of its supplier would produce a line that the Office Virtual refuses, and one inexact line rejects the whole file.");
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAPurchaseThatCanBeFiled_KeepsItsLineInTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            SeededPurchase(companyId, "C-1"));

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var file = ((Either<Error, Sales606TextDto>.Right)result).Value;
        var lines = file.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the purchase.");
        lines[0].Should().Be("101234563|202611|1");
        var fields = lines[1].Split('|');
        fields[0].Should().Be("130862346", "the identification of the supplier.");
        fields[3].Should().Be("B0100000001", "the fiscal document of the purchase.");
        fields[5].Should().Be("20261115", "the date of the document.");
    }

    // The rule that leaves a purchase out of the file lives in the reader:
    // a purchase without a fiscal document or without the identification of
    // its supplier would produce a line that the Office Virtual refuses, and
    // one inexact line rejects the whole file. The reader is real here, so
    // the file is what the test sees.
    private static async Task<IUnitOfWork> BuildUnitOfWorkWithARealReader(
        SqliteConnection connection, Guid companyId, params Purchase[] purchases)
    {
        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        context.Companies.Add(new Company
        {
            Id = companyId,
            Name = "Test Company",
            TaxId = "130862346",
            Address = "1 A Street",
            LegalName = "Test Company Legal",
            Email = "a@company.test",
            Phone = "809-555-1234",
            IsActive = true
        });

        context.Purchases.AddRange(purchases);
        await context.SaveChangesAsync();

        var mockUnitOfWork = new Mock<IUnitOfWork>();
        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(new DgiiReportRepository(context));

        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(companyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = companyId, TaxId = CompanyRnc });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        return mockUnitOfWork.Object;
    }

    private static Purchase SeededPurchase(
        Guid companyId, string code, string? ncf = "B0100000001", string? supplierTaxId = "130862346")
    {
        var purchase = new Purchase
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Code = code,
            BusinessDate = new DateOnly(2026, 11, 15),
            Status = EntityStatus.Completed,
            SupplierName = "Proveedor",
            SupplierTaxId = supplierTaxId,
            Ncf = ncf,
            PaymentMethod = PurchasePaymentMethod.Cash,
            PurchaseKind = PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale
        };

        purchase.AddItem(null, "Producto", 1, 1000m, TaxCode.ItbisTasa1, SupplyKind.Good);

        return purchase;
    }

    [Fact]
    public async Task GetSales606TextAsync_WithMorePurchasesThanTheFormatAdmits_ReturnsLeft()
    {
        // ARRANGE
        var sources = Enumerable.Range(0, Sales606TextWriter.MaxRecords + 1)
            .Select(index => Purchase(documentNumber: $"B010000{index:000000}"))
            .ToArray();

        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(sources);
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Left>();
        var error = ((Either<Error, Sales606TextDto>.Left)result).Value;
        error.Message.Should().Be(Sales606TextWriter.MaxRecordsExceededMessage,
            "the instructivo admits ten thousand records in the 606: a file with more is refused by the Office Virtual.");
    }

    [Fact]
    public async Task GetSales606TextAsync_WithACompanyWithoutAnRnc_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchases(Purchase());
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = string.Empty });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Left>();
        var error = ((Either<Error, Sales606TextDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportTaxpayerRncRequiredMessage);
    }
}
