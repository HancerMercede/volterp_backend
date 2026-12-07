using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class SalePaymentFactsTests
{
    private readonly Mock<IElectronicInvoiceService> _emissions = new();
    private readonly Mock<INormalFiscalDocumentService> _normalDocuments = new();

    [Fact]
    public async Task CreateSaleAsync_WithAPaymentMethodAndAnIncomeType_CarriesThemToTheSale()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        Sale? created = null;

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => { created = s; return s; });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            },
            PaymentMethod: PaymentMethod.DebitCreditCard,
            IncomeType: IncomeType.RentalsIncome);

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        created.Should().NotBeNull();
        created!.PaymentMethod.Should().Be(PaymentMethod.DebitCreditCard);
        created.IncomeType.Should().Be(IncomeType.RentalsIncome);
    }

    [Fact]
    public async Task CreateSaleAsync_WithoutAPaymentMethodOrAnIncomeType_KeepsTheDefaults()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        Sale? created = null;

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => { created = s; return s; });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            });

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        created.Should().NotBeNull();
        created!.PaymentMethod.Should().Be(PaymentMethod.Cash);
        created.IncomeType.Should().Be(IncomeType.OperatingIncome);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithAPaymentMethodAndAnIncomeType_CarriesThemToTheSale()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            },
            PaymentMethod: PaymentMethod.CreditSale,
            IncomeType: IncomeType.FinancialIncome);

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        existingSale.PaymentMethod.Should().Be(PaymentMethod.CreditSale);
        existingSale.IncomeType.Should().Be(IncomeType.FinancialIncome);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithoutAnIncomeType_KeepsTheIncomeTheSaleAlreadyHad()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            PaymentMethod = PaymentMethod.Barter, IncomeType = IncomeType.ExtraordinaryIncome,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            },
            PaymentMethod: PaymentMethod.GiftVoucher);

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        existingSale.PaymentMethod.Should().Be(PaymentMethod.GiftVoucher);
        existingSale.IncomeType.Should().Be(IncomeType.ExtraordinaryIncome,
            "a request that does not bring the type of income leaves the one the sale already had.");
    }

    [Fact]
    public async Task CreateSaleAsync_WithAPaymentMethodThatIsNotACasilla_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            },
            PaymentMethod: (PaymentMethod)99);

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be(Constants.SalePaymentMethodInvalidMessage);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithAnIncomeTypeThatIsNotACasilla_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, _emissions.Object, _normalDocuments.Object, Stager().Object, Codes().Object);
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            },
            IncomeType: (IncomeType)99);

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be(Constants.SaleIncomeTypeInvalidMessage);
    }

    // The journal and the code generator are collaborators of the service:
    // the tests that do not care about them get a stub that answers.
    private static Mock<IJournalEntryStagerService> Stager()
    {
        var stager = new Mock<IJournalEntryStagerService>();
        stager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Source = JournalSource.Sale
            }));
        stager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry { Id = Guid.NewGuid() }));
        return stager;
    }

    private static Mock<ICodeGeneratorService> Codes()
    {
        var codes = new Mock<ICodeGeneratorService>();
        codes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Vent-001");
        return codes;
    }
}
