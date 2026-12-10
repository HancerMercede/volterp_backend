using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
using Volterp.ElectronicInvoicing.Signing;
using Volterp.ElectronicInvoicing.Xml;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Volterp.Tests.Integration;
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

    // The electronic invoice the taxpayer received, as the reader brings it:
    // the facts of the signed document, or the reason it could not be read.
    private static ReceivedEcf606SourceDto Received(
        DateOnly? documentDate = null,
        string documentNumber = "E310000000001",
        string issuerTaxId = CompanyRnc,
        string? excludedReason = null,
        bool amountsIncludeItbis = false,
        EcfPaymentType? paymentType = EcfPaymentType.Cash,
        string? modifiedDocumentNumber = null,
        DateOnly? receivedAt = null,
        params Sales606ItemSourceDto[] items)
        => new(
            issuerTaxId,
            documentNumber,
            documentDate,
            items.Length > 0
                ? items
                : [new Sales606ItemSourceDto(1000m, SupplyKind.Good, TaxCode.ItbisTasa1)],
            amountsIncludeItbis,
            paymentType,
            modifiedDocumentNumber,
            receivedAt ?? new DateOnly(2026, 11, 14),
            excludedReason);

    // The taxpayer that files: the file is named after it and the header of
    // the format carries it.
    private static void WithTaxpayer(Mock<IUnitOfWork> unitOfWork)
    {
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });
        unitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);
    }

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IDgiiReportRepository> Reports) BuildUnitOfWorkWithPurchases(
        params Sales606SourceDto[] sources)
        => BuildUnitOfWorkWithPurchasesAndReceived([], sources);

    // The reader brings the purchases of the period and the electronic
    // invoices the taxpayer received.
    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IDgiiReportRepository> Reports) BuildUnitOfWorkWithPurchasesAndReceived(
        IReadOnlyList<ReceivedEcf606SourceDto> received,
        params Sales606SourceDto[] sources)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();

        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);
        mockReports
            .Setup(r => r.GetSales606SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Sales606SourceDto>)sources.ToList());
        mockReports
            .Setup(r => r.GetReceivedElectronicInvoiceSourcesAsync(
                It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(received);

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

    // An electronic invoice the taxpayer received is a purchase of the 606:
    // the instructivo says that the electronic documents acquired from the
    // authorized issuers are remitted in the format 606.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoice_BringsItsAmountsItsItbisAndItsSupplier()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                items:
                [
                    Line(250m, SupplyKind.Service, TaxCode.ItbisTasa2),
                    Line(1000m, SupplyKind.Good, TaxCode.ItbisTasa1)
                ])]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var rows = Purchases(result);
        rows.Should().HaveCount(1);
        var row = rows[0];
        row.DocumentNumber.Should().Be("E310000000001", "the fiscal document number is the e-NCF.");
        row.DocumentDate.Should().Be(new DateOnly(2026, 11, 14),
            "the date of the document is the date of issue of the signed document.");
        row.SupplierIdentification.Should().Be(CompanyRnc, "the supplier is the issuer of the document.");
        row.IdentificationType.Should().Be("1");
        row.ServicesAmount.Should().Be(250m,
            "the amount of the services is the sum of the lines of the signed document that are services.");
        row.GoodsAmount.Should().Be(1000m,
            "the amount of the goods is the sum of the lines of the signed document that are goods.");
        row.TotalAmount.Should().Be(1250m, "the total is the goods plus the services.");
        row.ItbisInvoiced.Should().Be(220m,
            "the ITBIS is the rate of every line of the signed document applied to its amount, rounded at the line.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoiceOfAnotherMonth_LeavesItOut()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 12, 1))]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result).Should().BeEmpty(
            "the period of the report is the month of the document, the one the signed document carries.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoiceThatDoesNotRead_LeavesItOut()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: null,
                excludedReason: "The digital signature of the signed document does not verify.")]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result).Should().BeEmpty(
            "the signature is the gate: a document that does not read does not reach the file.");
    }

    // A purchase of the ERP and an electronic invoice the taxpayer received
    // that carry the same document number are the same document, and the
    // Office Virtual refuses a document that is reported twice.
    [Fact]
    public async Task GetSales606RowsAsync_WithAPurchaseAndAReceivedElectronicInvoiceOfTheSameDocument_KeepsOneLineWithTheAmountsOfTheSignedDocument()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                documentNumber: "E310000000001",
                items: [Line(1000m, SupplyKind.Good, TaxCode.ItbisTasa1)])],
            Purchase(
                documentNumber: "E310000000001",
                purchaseKind: PurchaseKind.Rentals,
                paymentDate: new DateOnly(2026, 11, 20),
                paymentMethod: PurchasePaymentMethod.CreditSale,
                items: [Line(5000m, SupplyKind.Good, TaxCode.ItbisTasa1)]));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var rows = Purchases(result);
        rows.Should().HaveCount(1, "the file carries one line per fiscal document.");
        var row = rows[0];
        row.GoodsAmount.Should().Be(1000m,
            "the amounts come from the signed document: it is the truth about the document.");
        row.ItbisInvoiced.Should().Be(180m,
            "the ITBIS comes from the signed document too.");
        row.DocumentDate.Should().Be(new DateOnly(2026, 11, 14),
            "the date of the document is the date of issue of the signed document.");
        row.PurchaseKind.Should().Be("3",
            "the kind of the purchase comes from the purchase when there is one.");
        row.PaymentDate.Should().Be(new DateOnly(2026, 11, 20),
            "the date of the payment comes from the purchase when there is one.");
        row.PaymentMethod.Should().Be("4",
            "the form of payment comes from the purchase when there is one.");
    }

    // The electronic document does not carry the modified document nor the
    // date of the payment: nothing is invented for them. The form of
    // payment it does carry is the one of its "TipoPago".
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoice_LeavesTheColumnsItDoesNotCarryEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14))]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Purchases(result)[0];
        row.ModifiedDocumentNumber.Should().BeNull(
            "a document that is not a note does not carry a modified document.");
        row.PaymentDate.Should().BeNull(
            "the electronic document does not carry the date of the payment.");
        row.PaymentMethod.Should().Be("1",
            "the form of payment comes from the TipoPago of the signed document.");
        row.PurchaseKind.Should().Be("9",
            "the electronic document does not carry the nature of the purchase: the default of the model is that it forms part of the cost of sale.");
    }

    // The withholdings and the other taxes are not in the electronic
    // document either: they stay empty, and the file puts a zero in them.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoice_LeavesTheColumnsTheDomainDoesNotCarryEmpty()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14))]);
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

    // The signed document says how the purchase was paid in its "TipoPago",
    // and the format of the 606 asks the same thing in its own vocabulary:
    // the cash is the first form of payment and the credit is the fourth.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoicePaidInCash_ReportsTheCashAsItsFormOfPayment()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Cash)]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].PaymentMethod.Should().Be("1",
            "the cash of the signed document is the first form of payment of the 606.");
    }

    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoicePaidOnCredit_ReportsTheCreditAsItsFormOfPayment()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Credit)]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].PaymentMethod.Should().Be("4",
            "the credit of the signed document is the fourth form of payment of the 606: the purchase to credit.");
    }

    // A credit or debit note carries the document it modifies: the Office
    // Virtual raises an alert when the affected document was not remitted.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedCreditNote_ReportsTheDocumentItModifies()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                documentNumber: "B340000000001",
                modifiedDocumentNumber: "B310000000001")]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result)[0].ModifiedDocumentNumber.Should().Be("B310000000001",
            "the note carries the document it modifies in the fifth casilla of the 606.");
    }

    // The purchase of the ERP is the accountant's own document: it is the
    // source of the form of payment and of the document it modifies.
    [Fact]
    public async Task GetSales606RowsAsync_WithAPurchaseAndAReceivedNote_KeepsThePurchaseAsTheSource()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                documentNumber: "B340000000001",
                paymentType: EcfPaymentType.Credit,
                modifiedDocumentNumber: "B310000000001")],
            Purchase(
                documentNumber: "B340000000001",
                modifiedDocumentNumber: "B300000000001",
                paymentMethod: PurchasePaymentMethod.CreditSale));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var row = Purchases(result)[0];
        row.PaymentMethod.Should().Be("4",
            "the form of payment comes from the purchase of the ERP when there is one.");
        row.ModifiedDocumentNumber.Should().Be("B300000000001",
            "the document it modifies comes from the purchase of the ERP when there is one.");
    }

    // A document that does not say how it was paid in the vocabulary of the
    // 606 and has no purchase of the ERP that carries the form of payment
    // stays out of the file: the casilla would come empty and one inexact
    // line rejects the whole form.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoiceThatDoesNotSayHowItWasPaid_LeavesItOut()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Free)]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        Purchases(result).Should().BeEmpty(
            "the document does not say how it was paid in the vocabulary of the 606, and no purchase of the ERP carries the form of payment for it.");
    }

    // The same document with a purchase of the ERP is filed: the purchase
    // carries the form of payment.
    [Fact]
    public async Task GetSales606RowsAsync_WithAReceivedElectronicInvoiceThatDoesNotSayHowItWasPaidAndAPurchase_KeepsItInTheFile()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                documentNumber: "B340000000001",
                paymentType: EcfPaymentType.Free)],
            Purchase(
                documentNumber: "B340000000001",
                paymentMethod: PurchasePaymentMethod.Cash));
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var rows = Purchases(result);
        rows.Should().HaveCount(1);
        rows[0].PaymentMethod.Should().Be("1",
            "the purchase of the ERP carries the form of payment, so the document can be filed.");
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

    // The electronic invoice the taxpayer received reaches the file with the
    // facts of the signed document: the reader is real here, so the file is
    // what the test sees.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoice_KeepsItsLineInTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            [],
            [ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Signed(
                    new DateOnly(2026, 11, 14),
                    (1000m, EcfItemKind.Goods, TaxCode.ItbisTasa1)))]);

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the electronic invoice.");
        lines[0].Should().Be("101234563|202611|1");
        var fields = lines[1].Split('|');
        fields[0].Should().Be("130862346", "the identification of the supplier is the issuer of the document.");
        fields[1].Should().Be("1", "the type of that identification is derived with the validator of the domain.");
        fields[2].Should().Be("09", "the kind of the purchase is the default of the model.");
        fields[3].Should().Be("E310000000001", "the fiscal document number is the e-NCF.");
        fields[4].Should().BeEmpty("the electronic document does not carry a modified document.");
        fields[5].Should().Be("20261114", "the date of the document is the date of issue of the signed document.");
        fields[6].Should().BeEmpty("the electronic document does not carry the date of the payment.");
        fields[8].Should().Be("1000.00", "the amount of the goods comes from the signed document.");
        fields[9].Should().Be("1000.00", "the total is the goods plus the services.");
        fields[10].Should().Be("180.00", "the ITBIS comes from the signed document.");
        fields[11].Should().Be("0.00", "the columns the electronic document does not have go in zero.");
        fields[21].Should().Be("0.00", "the columns the electronic document does not have go in zero.");
        fields[22].Should().Be("01", "the cash of the signed document is the first form of payment of the 606.");
    }

    // The form of payment of the signed document is the same fact the 606
    // asks in its own vocabulary: the cash is the first form of payment and
    // the credit is the fourth.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoicePaidInCash_PutsTheCashInItsCasilla()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Cash)]);
        WithTaxpayer(mockUnitOfWork);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the electronic invoice.");
        lines[1].Split('|')[22].Should().Be("01",
            "the cash of the signed document is the first form of payment of the 606.");
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoicePaidOnCredit_PutsTheCreditInItsCasilla()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Credit)]);
        WithTaxpayer(mockUnitOfWork);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the electronic invoice.");
        lines[1].Split('|')[22].Should().Be("04",
            "the credit of the signed document is the fourth form of payment of the 606: the purchase to credit.");
    }

    // A credit or debit note carries the document it modifies: the Office
    // Virtual raises an alert when the affected document was not remitted.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedCreditNote_PutsTheDocumentItModifiesInItsCasilla()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(
                documentDate: new DateOnly(2026, 11, 14),
                documentNumber: "B340000000001",
                modifiedDocumentNumber: "B310000000001")]);
        WithTaxpayer(mockUnitOfWork);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the note.");
        lines[1].Split('|')[4].Should().Be("B310000000001",
            "the note carries the document it modifies in the fifth casilla of the 606.");
    }

    // A document that does not say how it was paid in the vocabulary of the
    // 606 and has no purchase of the ERP that carries the form of payment
    // stays out of the file: the casilla would come empty and one inexact
    // line rejects the whole form.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoiceThatDoesNotSayHowItWasPaid_LeavesItOutOfTheFile()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkWithPurchasesAndReceived(
            [Received(documentDate: new DateOnly(2026, 11, 14), paymentType: EcfPaymentType.Free)]);
        WithTaxpayer(mockUnitOfWork);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(1, "the header alone: the document does not say how it was paid.");
        lines[0].Should().Be("101234563|202611|0");
    }

    // The reader of the e-CF is real here: the signed note carries the
    // document it modifies and says how it was paid, and the file is what
    // the test sees.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedCreditNote_KeepsTheDocumentItModifiesInItsCasilla()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            [],
            [ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                SignedCreditNote(new DateOnly(2026, 11, 14), "B340000000001", "B310000000001"),
                "B340000000001")]);

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(2, "the header and the line of the note.");
        var fields = lines[1].Split('|');
        fields[3].Should().Be("B340000000001", "the fiscal document number is the e-NCF.");
        fields[4].Should().Be("B310000000001",
            "the note carries the document it modifies in the fifth casilla of the 606.");
        fields[22].Should().Be("01",
            "the cash of the signed document is the first form of payment of the 606.");
    }

    // The credit note the taxpayer received: the signed document with the
    // reference to the invoice it modifies.
    private static string SignedCreditNote(DateOnly issuedAt, string encf, string modifiedEncf)
    {
        var lines = new List<EcfItem>
        {
            new()
            {
                LineNumber = 1,
                TaxTreatment = TaxCode.ItbisTasa1,
                Name = "Producto",
                Kind = EcfItemKind.Goods,
                Quantity = 1m,
                UnitPrice = 1000m,
                Amount = 1000m
            }
        };

        var moment = issuedAt.ToDateTime(new TimeOnly(10, 30));

        var document = new EcfDocument
        {
            DocumentType = EcfDocumentType.CreditNote,
            Identity = new EcfIdentity
            {
                LineAmountsIncludeItbis = false,
                ENCF = encf,
                SequenceExpiresAt = new DateTime(2028, 12, 31),
                TypeIncome = EcfTypeIncome.Operations,
                PaymentType = EcfPaymentType.Cash,
                CreditNoteBeyondThirtyDays = false
            },
            Issuer = new EcfIssuer
            {
                TaxId = "130862346",
                BusinessName = "Proveedor SRL",
                Address = "Calle Duarte 45, Santo Domingo",
                IssuedAt = moment
            },
            Buyer = null,
            Totals = EcfTotalsCalculator.Calculate(lines),
            Items = lines,
            Reference = new EcfReference
            {
                ModifiedENCF = modifiedEncf,
                ModifiedAt = new DateTime(2026, 10, 1),
                ModificationCode = EcfModificationCode.CorrectsAmounts
            },
            SignedAt = moment
        };

        return new XmlDsigEcfSigner().Sign(new EcfXmlWriter().Write(document), NoteCertificate);
    }

    // The certificate the note is signed with: a self-signed one that stands
    // for the issuer of the document.
    private static readonly X509Certificate2 NoteCertificate = CreateNoteCertificate();

    private static X509Certificate2 CreateNoteCertificate()
    {
        const string password = "volterp-note-test-password";

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Volterp Received Note Test, C=DO",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(365));

        return X509CertificateLoader.LoadPkcs12(
            certificate.Export(X509ContentType.Pfx, password),
            password,
            X509KeyStorageFlags.EphemeralKeySet);
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoiceCommerciallyRejected_LeavesItOutOfTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            [],
            [ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Signed(new DateOnly(2026, 11, 14)),
                approvalStatus: ReceivedElectronicInvoiceApprovalStatus.Rejected)]);

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(1, "the header alone: a document the DGII rejected is not a purchase to file.");
    }

    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoiceWhoseAmountsIncludeTheItbis_ReportsTheAmountWithoutTaxes()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            [],
            [ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.SignedWithTaxIncluded(
                    new DateOnly(2026, 11, 14),
                    (1180m, EcfItemKind.Goods, TaxCode.ItbisTasa1)))]);

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        var fields = lines[1].Split('|');
        fields[8].Should().Be("1000.00", "the amount of the goods is without taxes: the document said the amount includes the ITBIS.");
        fields[9].Should().Be("1000.00", "the total is the goods plus the services.");
        fields[10].Should().Be("180.00", "the ITBIS is the rate of that base.");
    }

    // The signature is the gate: a document that does not read stays out of
    // the file, the same way a purchase that cannot be filed is left out.
    [Fact]
    public async Task GetSales606TextAsync_WithAReceivedElectronicInvoiceWhoseSignatureDoesNotVerify_LeavesItOutOfTheFile()
    {
        // ARRANGE
        var companyId = Guid7TestValues.CompanyA;

        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var unitOfWork = await BuildUnitOfWorkWithARealReader(
            connection,
            companyId,
            [],
            [ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 11, 14)))]);

        var service = new DgiiReportService(unitOfWork);

        // ACT
        var result = await service.GetSales606TextAsync(2026, 11, companyId);

        // ASSERT
        result.Should().BeOfType<Either<Error, Sales606TextDto>.Right>();
        var lines = ((Either<Error, Sales606TextDto>.Right)result).Value.Content.Split("\r\n");
        lines.Should().HaveCount(1, "the header and no line: the document does not read.");
        lines[0].Should().Be("101234563|202611|0");
    }

    // The rule that leaves a purchase out of the file lives in the reader:
    // a purchase without a fiscal document or without the identification of
    // its supplier would produce a line that the Office Virtual refuses, and
    // one inexact line rejects the whole file. The reader is real here, so
    // the file is what the test sees.
    private static async Task<IUnitOfWork> BuildUnitOfWorkWithARealReader(
        SqliteConnection connection, Guid companyId, params Purchase[] purchases)
        => await BuildUnitOfWorkWithARealReader(connection, companyId, purchases, []);

    // The reader is real here, so the file is what the test sees: the
    // purchases of the period and the electronic invoices the taxpayer
    // received, with the signed document the way the DGII sends it.
    private static async Task<IUnitOfWork> BuildUnitOfWorkWithARealReader(
        SqliteConnection connection,
        Guid companyId,
        Purchase[] purchases,
        ReceivedElectronicInvoice[] received)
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
        context.ReceivedElectronicInvoices.AddRange(received);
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

    // The rows of the 608: the screen of the period asks for the annulled
    // documents of the month, the same way it asks for the detail of the 607.
    [Fact]
    public async Task GetSales608RowsAsync_WithAnAnnulledDocument_ReturnsOneRowPerAnnulledDocument()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();

        mockReports.Setup(r => r.GetSales608SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Sales608SourceDto>
            {
                new("B0100000048", DocumentDate, AnnulmentType.ProductReturn)
            });
        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetSales608RowsAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, IReadOnlyList<Sales608RowDto>>.Right>();
        var rows = ((Either<Error, IReadOnlyList<Sales608RowDto>>.Right)result).Value;
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000048");
        rows[0].DocumentDate.Should().Be(DocumentDate);
        rows[0].AnnulmentType.Should().Be("06",
            "the format wants the type of the annulment in its casilla, with two digits.");
    }

    // The reader brings everything the summary of the period needs: the
    // sales, the annulled documents, the purchases, the electronic invoices
    // the taxpayer received and the two lists of what stayed out.
    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IDgiiReportRepository> Reports) BuildUnitOfWorkForTheSummary(
        IReadOnlyList<Sales607SourceDto>? sales = null,
        IReadOnlyList<Sales608SourceDto>? annulled = null,
        IReadOnlyList<Sales606SourceDto>? purchases = null,
        IReadOnlyList<ReceivedEcf606SourceDto>? received = null,
        IReadOnlyList<ExcludedPurchase606SourceDto>? excludedPurchases = null,
        IReadOnlyList<ExcludedReceivedEcf606SourceDto>? excludedReceived = null)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IDgiiReportRepository>();
        var mockCompanies = new Mock<ICompanyRepository>();

        mockUnitOfWork.Setup(u => u.DgiiReports).Returns(mockReports.Object);
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = CompanyRnc });

        mockReports
            .Setup(r => r.GetSales607SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales ?? []);
        mockReports
            .Setup(r => r.GetSales608SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(annulled ?? []);
        mockReports
            .Setup(r => r.GetSales606SourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchases ?? []);
        mockReports
            .Setup(r => r.GetReceivedElectronicInvoiceSourcesAsync(
                It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(received ?? []);
        mockReports
            .Setup(r => r.GetExcludedPurchasesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(excludedPurchases ?? []);
        mockReports
            .Setup(r => r.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(excludedReceived ?? []);

        return (mockUnitOfWork, mockReports);
    }

    private static DgiiPeriodSummaryDto Summary(Either<Error, DgiiPeriodSummaryDto> result)
        => ((Either<Error, DgiiPeriodSummaryDto>.Right)result).Value;

    // The summary of the period: the taxpayer that files, the period and the
    // three formats with the count of records their file carries and the name
    // of that file.
    [Fact]
    public async Task GetPeriodSummaryAsync_WithAMonth_SaysTheTaxpayerThePeriodAndTheThreeFormats()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary(
            sales: [Source("B0100000001", CompanyRnc)],
            annulled: [new Sales608SourceDto("B0100000048", DocumentDate, AnnulmentType.ProductReturn)],
            purchases: [Purchase()]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, DgiiPeriodSummaryDto>.Right>();
        var summary = Summary(result);
        summary.TaxpayerRnc.Should().Be(CompanyRnc);
        summary.Year.Should().Be(2026);
        summary.Month.Should().Be(11);
        summary.Formats.Should().HaveCount(3);
        summary.Formats.Select(format => format.Format).Should().Equal("607", "608", "606");
        summary.Formats[0].RecordCount.Should().Be(1,
            "the file of the 607 carries one line per fiscal document of the detail.");
        summary.Formats[0].FileName.Should().Be("DGII_F_607_101234563_202611.TXT");
        summary.Formats[1].RecordCount.Should().Be(1,
            "the file of the 608 carries one line per annulled document.");
        summary.Formats[1].FileName.Should().Be("DGII_F_608_101234563_202611.TXT");
        summary.Formats[2].RecordCount.Should().Be(1,
            "the file of the 606 carries one line per fiscal document of the purchases.");
        summary.Formats[2].FileName.Should().Be("DGII_F_606_101234563_202611.TXT");
    }

    // The purchases that stayed out of the file are named with the reason:
    // a purchase left out of the file is a purchase the Office Virtual would
    // reject, and only the accountant can fix it.
    [Fact]
    public async Task GetPeriodSummaryAsync_WithAMonth_SaysThePurchasesThatStayedOutAndWhy()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary(
            excludedPurchases:
            [
                new ExcludedPurchase606SourceDto(
                    "C-1", null, "Proveedor", null, DgiiExclusionReason.MissingFiscalDocument),
                new ExcludedPurchase606SourceDto(
                    "C-2", "B0100000002", "Proveedor", null, DgiiExclusionReason.MissingSupplierIdentification)
            ]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var summary = Summary(result);
        summary.Missing.Purchases.Should().HaveCount(2);
        summary.Missing.Purchases[0].Code.Should().Be("C-1");
        summary.Missing.Purchases[0].Reason.Should().Be(DgiiExclusionReason.MissingFiscalDocument,
            "a purchase without a fiscal document would produce a line of the 606 with an empty column.");
        summary.Missing.Purchases[1].Code.Should().Be("C-2");
        summary.Missing.Purchases[1].DocumentNumber.Should().Be("B0100000002");
        summary.Missing.Purchases[1].Reason.Should().Be(DgiiExclusionReason.MissingSupplierIdentification,
            "a purchase whose supplier has no identification would produce a line of the 606 with an empty column.");
    }

    // The electronic invoices the taxpayer received that stayed out of the
    // file are named with the reason that travels with the reading model.
    [Fact]
    public async Task GetPeriodSummaryAsync_WithAMonth_SaysTheElectronicDocumentsThatStayedOutAndWhy()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary(
            excludedReceived:
            [
                new ExcludedReceivedEcf606SourceDto(
                    CompanyRnc,
                    "E310000000001",
                    new DateOnly(2026, 11, 14),
                    DgiiExclusionReason.DocumentDoesNotRead,
                    "The digital signature of the signed document does not verify.",
                    null),
                new ExcludedReceivedEcf606SourceDto(
                    CompanyRnc,
                    "E310000000002",
                    new DateOnly(2026, 11, 15),
                    DgiiExclusionReason.CommercialApprovalRejected,
                    "The commercial approval of the document was rejected by the DGII.",
                    null)
            ]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var summary = Summary(result);
        summary.Missing.ElectronicDocuments.Should().HaveCount(2);
        summary.Missing.ElectronicDocuments[0].DocumentNumber.Should().Be("E310000000001");
        summary.Missing.ElectronicDocuments[0].Reason.Should().Be(DgiiExclusionReason.DocumentDoesNotRead);
        summary.Missing.ElectronicDocuments[0].Detail.Should().Be(
            "The digital signature of the signed document does not verify.",
            "the reason that travels with the reading model reaches the screen of the period.");
        summary.Missing.ElectronicDocuments[1].DocumentNumber.Should().Be("E310000000002");
        summary.Missing.ElectronicDocuments[1].Reason.Should().Be(DgiiExclusionReason.CommercialApprovalRejected);
        summary.Missing.ElectronicDocuments[1].Detail.Should().Be(
            "The commercial approval of the document was rejected by the DGII.");
    }

    // The document that does not say how it was paid in the vocabulary of the
    // 606 and has no purchase of the ERP that carries the form of payment
    // stays out of the file, and the accountant has to know why.
    [Fact]
    public async Task GetPeriodSummaryAsync_WithAReceivedElectronicInvoiceThatDoesNotSayHowItWasPaid_SaysWhyItStayedOut()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary(
            received:
            [
                Received(
                    documentDate: new DateOnly(2026, 11, 14),
                    documentNumber: "B340000000001",
                    paymentType: EcfPaymentType.Free)
            ]);
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var summary = Summary(result);
        summary.Formats[2].RecordCount.Should().Be(0,
            "the document cannot be filed: the casilla of the form of payment would come empty.");
        summary.Missing.ElectronicDocuments.Should().HaveCount(1);
        summary.Missing.ElectronicDocuments[0].DocumentNumber.Should().Be("B340000000001");
        summary.Missing.ElectronicDocuments[0].Reason.Should().Be(DgiiExclusionReason.MissingPaymentMethod,
            "the document does not say how it was paid and no purchase of the ERP carries the form of payment for it.");
    }

    // A period with nothing to file: the three formats are there, empty, and
    // nothing is missing.
    [Fact]
    public async Task GetPeriodSummaryAsync_WithoutAnythingToFile_SaysTheThreeFormatsEmptyAndNothingMissing()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        var summary = Summary(result);
        summary.Formats.Should().HaveCount(3);
        summary.Formats.Should().OnlyContain(format => format.RecordCount == 0);
        summary.Missing.Purchases.Should().BeEmpty();
        summary.Missing.ElectronicDocuments.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPeriodSummaryAsync_WithAMonthOutsideTheYear_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary();
        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 13, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, DgiiPeriodSummaryDto>.Left>();
        var error = ((Either<Error, DgiiPeriodSummaryDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportPeriodInvalidMessage);
    }

    [Fact]
    public async Task GetPeriodSummaryAsync_WithACompanyWithoutAnRnc_ReturnsLeft()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWorkForTheSummary();
        var mockCompanies = new Mock<ICompanyRepository>();
        mockCompanies.Setup(r => r.GetCompanyByIdAsync(Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Company { Id = Guid7TestValues.CompanyA, TaxId = string.Empty });
        mockUnitOfWork.Setup(u => u.Companies).Returns(mockCompanies.Object);

        var service = new DgiiReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, DgiiPeriodSummaryDto>.Left>();
        var error = ((Either<Error, DgiiPeriodSummaryDto>.Left)result).Value;
        error.Message.Should().Be(Constants.DgiiReportTaxpayerRncRequiredMessage);
    }
}
