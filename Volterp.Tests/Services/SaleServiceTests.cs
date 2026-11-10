using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Xunit;
using Volterp.Tests.TestHelpers;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.ElectronicInvoicing;

namespace Volterp.Tests.Services;

public class  SaleServiceTests
{
    private static readonly Guid ReceivableAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da1");
    private static readonly Guid SalesAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da2");
    private static readonly Guid TaxPayableAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da3");
    private static readonly Guid VoidEntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da4");
    [Fact]
    public async Task CreateSaleAsync_WithValidInput_LeavesTheProductStockAlone()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        // Batch query: GetProductsByIdsAsync instead of individual GetProductByIdAsync
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - a pending sale holds no stock
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task CreateSaleAsync_WithSeveralUnits_LeavesTheStockAlone()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test",
            Status: SaleStatus.Pending, Total: 1500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 15, 100, 1500)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        product.Stock.Should().Be(20);
    }

    [Fact]
    public async Task CreateSaleAsync_WithTaxedProduct_ComputesSubtotalItbisAndTotal()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product
        {
            Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Product", TaxCode = TaxCode.ItbisTasa2
        };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - the domain computes the breakdown, the request total is not trusted
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Subtotal.Should().Be(500);
        dto.Itbis.Should().Be(80);
        dto.Total.Should().Be(580);
        dto.Items.Should().ContainSingle().Which.TaxCode.Should().Be(TaxCode.ItbisTasa2);
    }

    [Fact]
    public async Task CreateSaleAsync_WithFiscalCreditAndClientTaxId_CopiesTheReceptorTaxId()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockClientsRepo = new Mock<IClientRepository>();

        var product = new Product
        {
            Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Product", TaxCode = TaxCode.ItbisTasa1
        };
        var client = new Client
        {
            Id = Guid7TestValues.ClientA, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Client", TaxId = "101010101"
        };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockClientsRepo.Setup(r => r.GetClientByIdAsync(Guid7TestValues.ClientA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.Clients).Returns(mockClientsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: Guid7TestValues.ClientA, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 100, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 1, 100, 100)
            },
            DocumentType: EcfDocumentType.FiscalCredit
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.DocumentType.Should().Be(EcfDocumentType.FiscalCredit);
        dto.ReceptorTaxId.Should().Be("101010101");
    }

    [Fact]
    public async Task CompleteSaleAsync_WithValidInput_SetsStatusToCompleted()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        sale.Status.Should().Be(SaleStatus.Completed);
        mockSalesRepo.Verify(r => r.UpdateSaleAsync(sale, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithValidInput_LeavesTheStockAlone()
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
        // Batch query: GetProductsByIdsAsync returns products for both old and new items
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800) // Changed from 5 to 8
            }
        );

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - a pending sale holds no stock, so the edit moves none
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task GetAllSalesAsync_ReturnsPagedResult()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var sales = new PagedResult<Sale>
        {
            Items = new List<Sale>
            {
                new() { Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500, ClienteName = "Client A" },
                new() { Id = Guid.NewGuid(), CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Completed, Total = 300, ClienteName = "Client B" }
            },
            PageNumber = 1,
            PageSize = 10,
            RowCount = 2,
            PageCount = 1
        };

        mockSalesRepo.Setup(r => r.GetAllSalesAsync(1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetAllSalesAsync(1, 10);

        // ASSERT
        result.Items.Should().HaveCount(2);
        result.RowCount.Should().Be(2);
    }

    [Fact]
    public async Task GetSalesByStatusAsync_ReturnsFilteredResults()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var sales = new PagedResult<Sale>
        {
            Items = new List<Sale>
            {
                new() { Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500, ClienteName = "Client A" }
            },
            PageNumber = 1,
            PageSize = 10,
            RowCount = 1,
            PageCount = 1
        };

        mockSalesRepo.Setup(r => r.GetSalesByStatusAsync(SaleStatus.Pending, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetSalesByStatusAsync(SaleStatus.Pending, 1, 10);

        // ASSERT
        result.Items.Should().HaveCount(1);
        result.Items.First().Status.Should().Be(SaleStatus.Pending);
    }

    [Fact]
    public async Task GetSaleByIdAsync_WhenFound_ReturnsSaleDto()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            ClienteName = "Test Client",
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetSaleByIdAsync(Guid7TestValues.SaleA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto?>.Right>();
        var dto = ((Either<Error, SaleDto?>.Right)result).Value;
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(Guid7TestValues.SaleA);
        dto.ClienteName.Should().Be("Test Client");
    }

    [Fact]
    public async Task GetSaleByIdAsync_WhenNotFound_ReturnsNull()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale?)null);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetSaleByIdAsync(Guid.NewGuid());

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto?>.Right>();
        var dto = ((Either<Error, SaleDto?>.Right)result).Value;
        dto.Should().BeNull();
    }

    [Fact]
    public async Task CreateSaleAsync_WithProductNotFound_DoesNotModifyStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        // Product not found in batch query
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid.NewGuid(), "NonExistent", null, null, null, 5, 100, 500) // product doesn't exist
            }
        );

        // ACT - should not throw, just doesn't decrement stock for missing products
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - sale created, no stock modification occurred
        result.Should().NotBeNull();
        mockSalesRepo.Verify(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateSaleAsync_WhenSaleNotFound_ThrowsSaleNotFoundException()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale?)null);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid.NewGuid(), Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Sale not found.");
    }

    [Fact]
    public async Task CompleteSaleAsync_WhenSaleNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale?)null);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid.NewGuid(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Sale not found.");
    }

    [Fact]
    public async Task DeleteSaleAsync_WhenSaleNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale?)null);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeleteSaleAsync(Guid.NewGuid(), Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("Sale not found.");
    }

    [Fact]
    public async Task DeleteSaleAsync_WhenSaleFound_CallsDelete()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>()
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateSaleAsync_WithInsufficientStock_CreatesThePendingSale()
    {
        // ARRANGE - product has only 5 in stock but we try to sell 10
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 5, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test",
            Status: SaleStatus.Pending, Total: 1000, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 10, 100, 1000) // 10 > 5 available
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - the stock is only checked at the completion
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(5); // Stock unchanged
    }

    [Fact]
    public async Task GetAllSalesAsync_WithPageZero_ReturnsResults()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var sales = new PagedResult<Sale>
        {
            Items = new List<Sale>
            {
                new() { Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500, ClienteName = "Client" }
            },
            PageNumber = 0,
            PageSize = 10,
            RowCount = 1,
            PageCount = 1
        };

        mockSalesRepo.Setup(r => r.GetAllSalesAsync(0, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetAllSalesAsync(0, 10);

        // ASSERT
        result.Items.Should().HaveCount(1);
        result.PageNumber.Should().Be(0);
    }

    [Fact]
    public async Task CreateSaleAsync_WhenCommitFails_ThrowsException()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database connection failed"));

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Database connection failed");
        // NOTE: In unit tests with mocks, stock changes persist in memory even when
        // commit fails. In a real DB transaction, this would be rolled back.
        // This test documents the current behavior - proper transaction handling
        // requires integration tests with a real database.
        product.Stock.Should().Be(10); // A pending sale holds no stock
    }

    [Fact]
    public async Task CreateSaleAsync_WithMultipleItems_LeavesEveryStockAlone()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product1 = new Product { Id = Guid7TestValues.ProductA, Stock = 100, CompanyId = Guid7TestValues.CompanyA, Name = "Product A" };
        var product2Id = Guid.NewGuid();
        var product3Id = Guid.NewGuid();
        var product2 = new Product { Id = product2Id, Stock = 50, CompanyId = Guid7TestValues.CompanyA, Name = "Product B" };
        var product3 = new Product { Id = product3Id, Stock = 25, CompanyId = Guid7TestValues.CompanyA, Name = "Product C" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product1, product2, product3 });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Bulk Client",
            Status: SaleStatus.Pending, Total: 3000, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Product A", null, null, null, 10, 100, 1000),
                new(product2Id, "Product B", null, null, null, 20, 50, 1000),
                new(product3Id, "Product C", null, null, null, 5, 200, 1000)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        product1.Stock.Should().Be(100);
        product2.Stock.Should().Be(50);
        product3.Stock.Should().Be(25);
    }

    [Fact]
    public async Task UpdateSaleAsync_WhenCommitFails_ReturnsTheError()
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
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Commit failed"));

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Commit failed");
        // A pending sale holds no stock, so the edit moves none
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithInsufficientStock_UpdatesThePendingSale()
    {
        // ARRANGE - existing sale has product with qty 4, product stock 5, update requests qty 10
        // After returns: 5 + 4 = 9, but new request needs 10, so insufficient
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 5, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 400,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 4, UnitPrice = 100, Subtotal = 400 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 1000, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 10, 100, 1000) // 10 > 9 available after return
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - the stock is only checked at the completion
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        product.Stock.Should().Be(5);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithANewQuantity_LeavesTheStockAlone()
    {
        // ARRANGE: sale.Items has ProductId=1 with qty=5 (stock was 20), request.Items has ProductId=1 with qty=3
        // Net = 3 - 5 = -2, so stock should be 18 (returns 2 more than deducts)
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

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

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 300, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 3, 100, 300)
            }
        );

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT: a pending sale holds no stock, so the edit moves none
        product.Stock.Should().Be(20);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithAProductThatIsNotFound_LeavesTheStockAlone()
    {
        // ARRANGE: request.Items has a product that doesn't exist in DB
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var existingProduct = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Existing Product" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Existing Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        // Only return existing product, not the non-existent one (id=999)
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { existingProduct });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Existing Product", null, null, null, 3, 100, 300),
                new(Guid.NewGuid(), "NonExistent", null, null, null, 5, 100, 500) // Product not in DB
            }
        );

        // ACT - should not throw, just skip the non-existent product
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - a pending sale holds no stock, so the edit moves none
        existingProduct.Stock.Should().Be(20);
    }

    [Fact]
    public async Task CompleteSaleAsync_WithDuplicateProductIds_DeductsTheGroupedQuantity()
    {
        // ARRANGE: the sale has two items with the same ProductId (qty 3 and qty 2)
        // The stock moves once, with the grouped quantity of 5
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 3, UnitPrice = 100, Subtotal = 300 },
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 2, UnitPrice = 100, Subtotal = 200 }
            }
        };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - grouped quantity 3 + 2 = 5 leaves the stock
        product.Stock.Should().Be(15);
    }

    [Fact]
    public async Task CreateSaleAsync_WithNoStock_CreatesThePendingSale()
    {
        // ARRANGE: product.Stock = 0, request qty = 1
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 0, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test",
            Status: SaleStatus.Pending, Total: 100, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 1, 100, 100)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - the stock is only checked at the completion
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(0); // Stock unchanged
    }

    [Fact]
    public async Task GetSalesByStatusAsync_WithNoMatchingStatus_ReturnsEmptyList()
    {
        // ARRANGE: mock returns empty list (no sales with requested status)
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var emptyResult = new PagedResult<Sale>
        {
            Items = new List<Sale>(),
            PageNumber = 1,
            PageSize = 10,
            RowCount = 0,
            PageCount = 0
        };

        mockSalesRepo.Setup(r => r.GetSalesByStatusAsync(SaleStatus.Completed, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(emptyResult);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetSalesByStatusAsync(SaleStatus.Completed, 1, 10);

        // ASSERT
        result.Items.Should().BeEmpty();
        result.RowCount.Should().Be(0);
    }

    [Fact]
    public async Task CompleteSaleAsync_WhenAlreadyCompleted_ThrowsInvalidOperationException()
    {
        // ARRANGE: sale already has status Completed
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Completed, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, stager, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Invalid sale state transition: 'Completed' → 'Completed'");
        stager.Verify(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(),
            It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteSaleAsync_OfAPendingSale_DoesNotRestoreTheStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 5, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT - a pending sale holds no stock, so the delete returns none
        product.Stock.Should().Be(5);
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteSaleAsync_WithInsufficientStock_ReturnsTheInsufficientStockError()
    {
        // ARRANGE - product has only 3 in stock but sale item requires 10
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 3, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 1000,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 100, Subtotal = 1000 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Contain("Insufficient stock");
        // A completion that cannot be satisfied leaves the sale pending and the stock alone
        sale.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(3);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteSaleAsync_WithValidStock_SetsStatusToCompleted()
    {
        // ARRANGE - product has sufficient stock
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        sale.Status.Should().Be(SaleStatus.Completed);
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Completed);
        mockSalesRepo.Verify(r => r.UpdateSaleAsync(sale, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteSaleAsync_WhenProductNotFoundInMap_SkipsGracefully()
    {
        // ARRANGE - product no longer exists
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid.NewGuid(), ProductName = "Deleted Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        // Product not found in batch query
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT - should not throw, just skip gracefully
        var act = () => service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT
        await act.Should().NotThrowAsync();
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteSaleAsync_WhenCommitFails_ReturnsTheError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 5, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database connection failed"));

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("Database connection failed");
        // A pending sale holds no stock, so the delete returns none
        product.Stock.Should().Be(5);
    }

    [Fact]
    public async Task CreateSaleAsync_MapsEveryItemFieldToEntity()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        Sale? capturedSale = null;
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Callback<Sale, CancellationToken>((s, ct) => capturedSale = s)
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 100, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "Tools", "CODE-1", "https://img/product.png", 2, 50, 100)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - every field of the request item must reach the entity item
        capturedSale.Should().NotBeNull();
        var item = capturedSale!.Items.Should().ContainSingle().Subject;
        item.ProductId.Should().Be(Guid7TestValues.ProductA);
        item.ProductName.Should().Be("Test Product");
        item.ProductCategory.Should().Be("Tools");
        item.ProductCode.Should().Be("CODE-1");
        item.ProductImageUrl.Should().Be("https://img/product.png");
        item.Quantity.Should().Be(2);
        item.UnitPrice.Should().Be(50m);
        item.Subtotal.Should().Be(100m);
    }

    [Fact]
    public async Task UpdateSaleAsync_MapsEveryItemFieldToEntity()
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

        Sale? capturedSale = null;
        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Callback<Sale, CancellationToken>((s, ct) => capturedSale = s)
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 100, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "Tools", "CODE-1", "https://img/product.png", 2, 50, 100)
            }
        );

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - every field of the request item must reach the entity item
        capturedSale.Should().NotBeNull();
        var item = capturedSale!.Items.Should().ContainSingle().Subject;
        item.ProductId.Should().Be(Guid7TestValues.ProductA);
        item.ProductName.Should().Be("Test Product");
        item.ProductCategory.Should().Be("Tools");
        item.ProductCode.Should().Be("CODE-1");
        item.ProductImageUrl.Should().Be("https://img/product.png");
        item.Quantity.Should().Be(2);
        item.UnitPrice.Should().Be(50m);
        item.Subtotal.Should().Be(100m);
    }

    [Fact]
    public async Task CreateSaleAsync_WithoutCode_UsesTheGeneratedCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - the request carries no code, so the generator decides
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Code.Should().Be("Vent-001");
    }

    [Fact]
    public async Task CreateSaleAsync_WithUserCode_KeepsTheTrimmedUserCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            },
            Code: "  MY-SALE-1  "
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - the code of the user wins over the generator
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Code.Should().Be("MY-SALE-1");
    }

    [Fact]
    public async Task CreateSaleAsync_WithRepeatedCode_ReturnsCleanError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var otherSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA,
            Code = "DUP-1", Status = SaleStatus.Pending
        };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => otherSale.Code == code && excludeId != otherSale.Id);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            },
            Code: "DUP-1"
        );

        // ACT
        var result = await service.CreateSaleAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - a clean error, and the inventory was not touched
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        product.Stock.Should().Be(10);
        mockSalesRepo.Verify(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithoutCode_KeepsTheCurrentCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Code = "Vent-007",
            Status = SaleStatus.Pending, Total = 500,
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

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - the update does not carry a code, so the sale keeps the one it had
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Code.Should().Be("Vent-007");
    }

    [Fact]
    public async Task UpdateSaleAsync_WithItsOwnCode_KeepsTheCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Code = "Vent-007",
            Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        // The only sale holding that code is the one being updated: it must not
        // be reported as a conflict.
        mockSalesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => existingSale.Code == code && excludeId != existingSale.Id);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            },
            Code: "Vent-007"
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Code.Should().Be("Vent-007");
    }

    [Fact]
    public async Task UpdateSaleAsync_WithRepeatedCodeOfAnotherSale_ReturnsCleanError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Code = "Vent-007",
            Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };
        var otherSale = new Sale
        {
            Id = Guid.NewGuid(), CompanyId = Guid7TestValues.CompanyA,
            Code = "DUP-1", Status = SaleStatus.Pending
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockSalesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => otherSale.Code == code && excludeId != otherSale.Id);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            },
            Code: "DUP-1"
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - a clean error, and the inventory was not touched
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        product.Stock.Should().Be(10);
        mockSalesRepo.Verify(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateThenCompleteThenDelete_MovesTheStockOnceAndRefusesTheDelete()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });

        Sale? created = null;
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Callback<Sale, CancellationToken>((sale, _) => created = sale)
            .ReturnsAsync((Sale sale, CancellationToken _) => sale);
        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => created);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);

        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var stockAfterCreate = product.Stock;

        await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var stockAfterComplete = product.Stock;

        var deleted = await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);
        var stockAfterDelete = product.Stock;

        // ASSERT - the stock leaves once, at the completion, and the completed sale is frozen
        stockAfterCreate.Should().Be(20);
        stockAfterComplete.Should().Be(15);
        stockAfterDelete.Should().Be(15);
        deleted.Should().BeOfType<Either<Error, Unit>.Left>();
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateSaleAsync_WithPendingStatus_LeavesTheStockAlone()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - a pending sale holds no stock
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task CreateSaleAsync_WithCancelledStatus_ReturnsTheCancelledError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Cancelled, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("A sale cannot be cancelled through this request.");
        mockSalesRepo.Verify(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithPendingStatus_LeavesTheStockAlone()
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

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - a pending sale holds no stock, so the edit moves none
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task UpdateSaleAsync_OfACompletedSale_ReturnsTheFrozenError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var completedSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Completed, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(completedSale);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(new Mock<IProductRepository>().Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("A completed sale cannot be edited because it has a posted journal entry.");
        mockSalesRepo.Verify(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteSaleAsync_OfAPendingSale_DoesNotTouchTheStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 5, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT - a pending sale holds no stock, so the delete returns none
        product.Stock.Should().Be(5);
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteSaleAsync_OfACompletedSale_ReturnsTheFrozenError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var completedSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Completed, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(completedSale);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(new Mock<IProductRepository>().Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("A completed sale cannot be deleted because it has a posted journal entry.");
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteSaleAsync_WithInsufficientStock_LeavesTheSalePending()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 3, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 1000,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 100, Subtotal = 1000 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - a completion that cannot be satisfied leaves the sale pending
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        sale.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(3);
    }

    [Fact]
    public async Task CreateThenComplete_MovesTheStockOnce()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });

        Sale? created = null;
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Callback<Sale, CancellationToken>((sale, _) => created = sale)
            .ReturnsAsync((Sale sale, CancellationToken _) => sale);
        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => created);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, _, _) = BuildService(mockUnitOfWork, mockCodes.Object);

        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Pending, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        await service.CreateSaleAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the stock moves once for the whole sale
        product.Stock.Should().Be(15);
    }

    [Fact]
    public async Task CompleteSaleAsync_PostsTheEntryOfTheSale()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, stager, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the completion posts the entry of the sale
        stager.Verify(s => s.StageAsync(
            It.Is<CreateJournalEntryRequest>(r => r.SourceId == Guid7TestValues.SaleA),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateSaleAsync_WithCompletedStatus_CompletesTheSaleAndPostsTheEntry()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockSalesRepo.Setup(r => r.AddSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sale s, CancellationToken ct) => s);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockCodes = BuildCodeGenerator();
        var (service, stager, _) = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new CreateSaleRequest(
            ClienteId: null, ClienteName: "Test Client",
            Status: SaleStatus.Completed, Total: 500, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", null, null, null, 5, 100, 500)
            }
        );

        // ACT
        var result = await service.CreateSaleAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Completed);
        product.Stock.Should().Be(15);
        stager.Verify(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateSaleAsync_WithCompletedStatus_CompletesTheSaleAndPostsTheEntry()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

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

        var (service, stager, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Completed,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest,
            Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Completed);
        product.Stock.Should().Be(12);
        stager.Verify(s => s.StageAsync(
            It.Is<CreateJournalEntryRequest>(r => r.SourceId == Guid7TestValues.SaleA),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteSaleAsync_Twice_DoesNotPostTwice()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, stager, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var second = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        second.Should().BeOfType<Either<Error, SaleDto>.Left>();
        stager.Verify(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(),
            It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteSaleAsync_WhenTheEntryCannotBePosted_LeavesTheSalePendingAndTheStockUntouched()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var (service, _, accounts) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        // The chart of this company lacks the receivable account: the entry cannot be staged.
        accounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "1102", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Account?)null);

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the operation fails closed
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The account 1102 does not exist in this company.");
        sale.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(20);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateSaleAsync_OfACancelledSale_ReturnsTheCancelledError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var cancelledSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Cancelled, Total = 500,
            Items = new List<SaleItem>
            {
                new() { Id = Guid7TestValues.SaleA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cancelledSale);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(new Mock<IProductRepository>().Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdateSaleRequest(
            ClienteId: null, ClienteName: "Updated", Status: SaleStatus.Pending,
            Total: 800, Notes: null,
            Items: new List<CreateSaleItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", null, null, null, 8, 100, 800)
            }
        );

        // ACT
        var result = await service.UpdateSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("A cancelled sale cannot be edited or deleted.");
        mockSalesRepo.Verify(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteSaleAsync_OfACancelledSale_ReturnsTheCancelledError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();

        var cancelledSale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Cancelled, Total = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 10, UnitPrice = 50, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cancelledSale);
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(new Mock<IProductRepository>().Object);

        var (service, _, _) = BuildService(mockUnitOfWork, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("A cancelled sale cannot be edited or deleted.");
        mockSalesRepo.Verify(r => r.DeleteSaleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteSaleAsync_WithANonPostableAccount_LeavesTheSalePendingAndWritesNoEntry()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockAccounts = new Mock<IAccountRepository>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var sale = new Sale
        {
            Id = Guid7TestValues.SaleA, CompanyId = Guid7TestValues.CompanyA, Status = SaleStatus.Pending,
            Total = 500, Subtotal = 500,
            Items = new List<SaleItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // The receivable account exists but does not accept postings.
        var receivable = new Account
        {
            Id = ReceivableAccountId, CompanyId = Guid7TestValues.CompanyA, Code = "1102", IsPostable = false, IsActive = true
        };
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "1102", It.IsAny<CancellationToken>()))
            .ReturnsAsync(receivable);
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "4011", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("4011", SalesAccountId));
        mockAccounts.Setup(a => a.GetByIdAsync(ReceivableAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(receivable);
        mockAccounts.Setup(a => a.GetByIdAsync(SalesAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("4011", SalesAccountId));

        var mockCodes = BuildCodeGenerator();
        var service = new SaleService(mockUnitOfWork.Object,
            new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object), mockCodes.Object);

        // ACT
        var result = await service.CompleteSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - an entry that cannot be posted leaves the sale pending
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The account 1102 is not postable.");
        sale.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(20);
        mockJournalEntries.Verify(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── The void of a completed sale ───────

    [Fact]
    public async Task VoidSaleAsync_OfACompletedSale_ReversesTheEntryAndRestoresTheStockInOneCommit()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        var entry = PostedEntryOfTheSale();

        var harness = BuildVoidService(sale, product, entry);

        // The reversal is staged by the real seam: the mirror and the flip are the seam's work.
        var service = new SaleService(harness.UnitOfWork.Object,
            new JournalEntryStagerService(harness.UnitOfWork.Object, harness.Codes.Object), harness.Codes.Object);

        // ACT
        var result = await service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT - the entry is reversed, the stock returns and everything lands in one commit
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        harness.JournalEntries.Verify(j => j.AddEntryAsync(
            It.Is<JournalEntry>(mirror => mirror.ReversesEntryId == entry.Id), It.IsAny<CancellationToken>()),
            Times.Once);
        product.Stock.Should().Be(20);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VoidSaleAsync_OfACompletedSale_MarksTheSaleVoidedWithTheReasonAndTheActor()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        var dto = ((Either<Error, SaleDto>.Right)result).Value;
        dto.Status.Should().Be(SaleStatus.Voided);
        dto.VoidReason.Should().Be("The customer returned the merchandise.");
        dto.VoidedBy.Should().Be(Guid7TestValues.UserA);
        dto.VoidedAt.Should().NotBeNull();
        sale.Status.Should().Be(SaleStatus.Voided);
        sale.VoidReason.Should().Be("The customer returned the merchandise.");
        sale.VoidedBy.Should().Be(Guid7TestValues.UserA);
    }

    [Fact]
    public async Task VoidSaleAsync_OfAPendingSale_RefusesAndPointsAtDelete()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = PendingSale();
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT - a pending sale never happened: it is deleted, not voided
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("Only a completed sale can be voided; a pending sale is deleted instead.");
        sale.Status.Should().Be(SaleStatus.Pending);
        product.Stock.Should().Be(15);
        harness.Stager.Verify(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_OfAVoidedSale_Refuses()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        sale.Status = SaleStatus.Voided;
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The sale was already voided.");
        product.Stock.Should().Be(15);
        harness.Stager.Verify(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_WithoutAReason_Refuses()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("   "), Guid7TestValues.UserA);

        // ASSERT - a void without a reason is an audit hole
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The reason of the void is required.");
        sale.Status.Should().Be(SaleStatus.Completed);
        product.Stock.Should().Be(15);
        harness.Stager.Verify(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_WithAMissingProduct_RefusesAndWritesNothing()
    {
        // ARRANGE - the product of the sale no longer exists
        var sale = CompletedSale();
        var harness = BuildVoidService(sale, product: null, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT - a void that returns some items and not others leaves the inventory wrong
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The sale cannot be voided because one of its products no longer exists.");
        sale.Status.Should().Be(SaleStatus.Completed);
        harness.Stager.Verify(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        harness.JournalEntries.Verify(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_WhenTheReversalCannotBeStaged_RefusesAndWritesNothing()
    {
        // ARRANGE
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale());
        harness.Stager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToLeft(new Error(Constants.JournalEntryAlreadyReversedMessage)));

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT - the seam refused: nothing is written
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The entry was already reversed.");
        sale.Status.Should().Be(SaleStatus.Completed);
        product.Stock.Should().Be(15);
        harness.JournalEntries.Verify(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()),
            Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_WhenTheEntryIsNotPosted_Refuses()
    {
        // ARRANGE - the entry was already reversed by hand
        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 15, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var sale = CompletedSale();
        var harness = BuildVoidService(sale, product, PostedEntryOfTheSale(JournalEntryStatus.Reversed));

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise."), Guid7TestValues.UserA);

        // ASSERT - the void does not reverse twice
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        var error = ((Either<Error, SaleDto>.Left)result).Value;
        error.Message.Should().Be("The sale has no posted journal entry to reverse.");
        sale.Status.Should().Be(SaleStatus.Completed);
        product.Stock.Should().Be(15);
        harness.Stager.Verify(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // The sale service asks the generator for the code when the request does not
    // bring one.
    private static Mock<ICodeGeneratorService> BuildCodeGenerator(string code = "Vent-001")
    {
        var mockCodes = new Mock<ICodeGeneratorService>();
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(code);
        return mockCodes;
    }

    // ─────── The fixtures of the void ───────

    private sealed record VoidHarness(
        SaleService Service,
        Mock<IUnitOfWork> UnitOfWork,
        Mock<ISaleRepository> Sales,
        Mock<IProductRepository> Products,
        Mock<IJournalEntryRepository> JournalEntries,
        Mock<IJournalEntryStagerService> Stager,
        Mock<ICodeGeneratorService> Codes);

    private static Sale CompletedSale() => new Sale
    {
        Id = Guid7TestValues.SaleA,
        CompanyId = Guid7TestValues.CompanyA,
        Status = SaleStatus.Completed,
        Total = 500,
        Subtotal = 500,
        Items = new List<SaleItem>
        {
            new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
        }
    };

    private static Sale PendingSale() => new Sale
    {
        Id = Guid7TestValues.SaleA,
        CompanyId = Guid7TestValues.CompanyA,
        Status = SaleStatus.Pending,
        Total = 500,
        Subtotal = 500,
        Items = new List<SaleItem>
        {
            new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
        }
    };

    private static JournalEntry PostedEntryOfTheSale(JournalEntryStatus status = JournalEntryStatus.Posted)
    {
        var entry = new JournalEntry
        {
            Id = VoidEntryId,
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Ast-001",
            Description = "Sale Vent-001",
            Status = status,
            Source = JournalSource.Sale,
            SourceId = Guid7TestValues.SaleA,
            BusinessDate = new DateOnly(2026, 11, 7)
        };

        entry.Lines.Add(new JournalLine { AccountId = ReceivableAccountId, Debit = 500m });
        entry.Lines.Add(new JournalLine { AccountId = SalesAccountId, Credit = 500m });
        return entry;
    }

    private static VoidHarness BuildVoidService(Sale sale, Product? product, JournalEntry? entry)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSalesRepo = new Mock<ISaleRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockStager = new Mock<IJournalEntryStagerService>();
        var mockCodes = BuildCodeGenerator();

        mockSalesRepo.Setup(r => r.GetSaleByIdAsync(sale.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSalesRepo.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(product is null ? new List<Product>() : new List<Product> { product });
        mockJournalEntries.Setup(j => j.GetBySourceAsync(Guid7TestValues.CompanyA, JournalSource.Sale, sale.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockJournalEntries.Setup(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry added, CancellationToken _) => added);

        mockStager.Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry original, Guid companyId, Guid? userId, CancellationToken ct) =>
                Either<Error, JournalEntry>.ToRight(new JournalEntry
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    ReversesEntryId = original.Id,
                    Status = JournalEntryStatus.Posted
                }));

        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSalesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new SaleService(mockUnitOfWork.Object, mockStager.Object, mockCodes.Object);

        return new VoidHarness(service, mockUnitOfWork, mockSalesRepo, mockProductsRepo, mockJournalEntries,
            mockStager, mockCodes);
    }

    // The sale service posts the entry of a completed sale through the journal staging.
    private static (SaleService Service, Mock<IJournalEntryStagerService> Stager,
        Mock<IAccountRepository> Accounts) BuildService(Mock<IUnitOfWork> mockUnitOfWork, ICodeGeneratorService codes)
    {
        var mockStager = new Mock<IJournalEntryStagerService>();
        mockStager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreateJournalEntryRequest request, Guid companyId, Guid? userId, CancellationToken ct) =>
                Either<Error, JournalEntry>.ToRight(new JournalEntry
                {
                    Id = Guid.NewGuid(),
                    Source = JournalSource.Sale,
                    SourceId = request.SourceId
                }));

        var mockAccounts = new Mock<IAccountRepository>();
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "1102", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("1102", ReceivableAccountId));
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "4011", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("4011", SalesAccountId));
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "2102", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("2102", TaxPayableAccountId));
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);

        return (new SaleService(mockUnitOfWork.Object, mockStager.Object, codes), mockStager, mockAccounts);
    }

    private static Account Account(string code, Guid id) => new()
    {
        Id = id,
        CompanyId = Guid7TestValues.CompanyA,
        Code = code,
        IsPostable = true,
        IsActive = true
    };
}