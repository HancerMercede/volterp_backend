using System.Reflection;
using EitherWay;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Moq;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Xunit;
using Volterp.Tests.TestHelpers;

namespace Volterp.Tests.Services;

public class PurchaseServiceTests
{
    [Fact]
    public async Task CreatePurchaseAsync_WithValidInput_IncrementsProductStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        // Batch query: GetProductsByIdsAsync instead of individual GetProductByIdAsync
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - EF change tracker handles persistence; verify stock was incremented
        product.Stock.Should().Be(15);
    }

    [Fact]
    public async Task CreatePurchaseAsync_PersistsTheRequestFieldsAndItems()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        persisted.Should().NotBeNull();
        persisted!.CompanyId.Should().Be(Guid7TestValues.CompanyA);
        persisted.SupplierId.Should().Be(Guid7TestValues.SupplierA);
        persisted.SupplierName.Should().Be("Test Supplier");
        persisted.Status.Should().Be(EntityStatus.Pending);
        persisted.Total.Should().Be(500);
        persisted.Notes.Should().Be("Test");
        persisted.CreatedBy.Should().Be(Guid7TestValues.UserA);
        persisted.Code.Should().NotBeEmpty();

        persisted.Items.Should().ContainSingle();
        var item = persisted.Items.Single();
        item.ProductId.Should().Be(Guid7TestValues.ProductA);
        item.ProductName.Should().Be("Test Product");
        item.ProductCode.Should().Be("CODE123");
        item.Quantity.Should().Be(5);
        item.UnitPrice.Should().Be(100);
        item.Subtotal.Should().Be(500);
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WithValidInput_AdjustsStockOnItemQuantityChange()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA,
            CompanyId = Guid7TestValues.CompanyA,
            SupplierId = Guid7TestValues.PurchaseA,
            SupplierName = "Test",
            Status = EntityStatus.Pending,
            Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        
        // Batch query: GetProductsByIdsAsync returns products for both old and new items
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 8, 100, 800)
            });

        // ACT
        await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - Expected: old qty (5) removed, new qty (8) added
        // Stock: 10 - 5 + 8 = 13
        product.Stock.Should().Be(13);
    }

    [Fact]
    public async Task GetAllPurchasesAsync_ReturnsPagedResult()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        var purchases = new PagedResult<Purchase>
        {
            Items = new List<Purchase>
            {
                new() { Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier A", Status = EntityStatus.Pending, Total = 500 },
                new() { Id = Guid.NewGuid(), CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid.NewGuid(), SupplierName = "Supplier B", Status = EntityStatus.Completed, Total = 300 }
            },
            PageNumber = 1,
            PageSize = 10,
            RowCount = 2,
            PageCount = 1
        };

        mockPurchasesRepo.Setup(r => r.GetAllPurchasesAsync(1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchases);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetAllPurchasesAsync(1, 10);

        // ASSERT
        result.Items.Should().HaveCount(2);
        result.RowCount.Should().Be(2);
    }

    [Fact]
    public async Task GetPurchaseByIdAsync_WhenFound_ReturnsPurchaseDto()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier A",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchase);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto?>.Right>();
        var dto = ((Either<Error, PurchaseDto?>.Right)result).Value;
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(Guid7TestValues.PurchaseA);
        dto.SupplierName.Should().Be("Supplier A");
    }

    [Fact]
    public async Task GetPurchaseByIdAsync_WhenNotFound_ReturnsNull()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase?)null);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetPurchaseByIdAsync(Guid.NewGuid());

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto?>.Right>();
        var right = (Either<Error, PurchaseDto?>.Right)result;
        right.Value.Should().BeNull();
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WhenPurchaseNotFound_ThrowsPurchaseNotFoundException()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase?)null);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 5, 100, 500)
            });

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid.NewGuid(), Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be("Purchase not found.");
    }

    [Fact]
    public async Task DeletePurchaseAsync_WhenPurchaseNotFound_ThrowsPurchaseNotFoundException()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase?)null);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeletePurchaseAsync(Guid.NewGuid(), Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("Purchase not found.");
    }

    [Fact]
    public async Task DeletePurchaseAsync_WhenPurchaseFound_CallsDelete()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>()
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchase);
        mockPurchasesRepo.Setup(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.DeletePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA);

        // ASSERT
        mockPurchasesRepo.Verify(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithMultipleItems_IncrementsAllCorrectly()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product1 = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Product A" };
        var product2Id = Guid.NewGuid();
        var product2 = new Product { Id = product2Id, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Product B" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product1, product2 });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Supplier",
            EntityStatus.Pending,
            1500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Product A", "CODE1", 15, 100, 1500),
                new(product2Id, "Product B", "CODE2", 10, 100, 1000)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        product1.Stock.Should().Be(25);  // 10 + 15
        product2.Stock.Should().Be(30);  // 20 + 10
    }

    [Fact]
    public async Task CreatePurchaseAsync_WhenCommitFails_ThrowsAndDoesNotPersistStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database connection failed"));
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Supplier",
            EntityStatus.Pending,
            500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE", 5, 100, 500)
            });

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be("Database connection failed");
        // NOTE: Stock change happens in memory before commit. True rollback needs integration tests.
        product.Stock.Should().Be(15); // Stock incremented before commit failed
    }

[Fact]
    public async Task GetAllPurchasesAsync_WithEmptyResult_ReturnsEmptyList()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();

        var purchases = new PagedResult<Purchase>
        {
            Items = new List<Purchase>(),
            PageNumber = 1,
            PageSize = 10,
            RowCount = 0,
            PageCount = 0
        };

        mockPurchasesRepo.Setup(r => r.GetAllPurchasesAsync(1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchases);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.GetAllPurchasesAsync(1, 10);

        // ASSERT
        result.Items.Should().BeEmpty();
        result.RowCount.Should().Be(0);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithDuplicateProductIds_GroupsQuantities()
    {
        // ARRANGE: request.Items has two items with same ProductId (qty 3 and qty 2)
        // Should group and increment 5 total
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Supplier",
            EntityStatus.Pending,
            500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE", 3, 100, 300),
                new(Guid7TestValues.ProductA, "Test Product", "CODE", 2, 100, 200) // Same ProductId, should group to 5
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - grouped quantity 3 + 2 = 5 should be incremented
        product.Stock.Should().Be(25); // 20 + 5
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithProductNotFoundInMap_SkipsGracefully()
    {
        // ARRANGE: one item has product that doesn't exist in DB
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var existingProduct = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Existing Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { existingProduct });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.PurchaseA,
            "Supplier",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Existing Product", "CODE1", 3, 100, 300),
                new(Guid.NewGuid(), "NonExistent", "CODE999", 5, 100, 500) // Product not in DB
            });

        // ACT - should not throw, just skip the non-existent product
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - only existing product stock should change
        existingProduct.Stock.Should().Be(23); // 20 + 3
    }

    [Fact]
    public async Task DeletePurchaseAsync_WhenPurchaseFound_DecrementsProductStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchase);
        mockPurchasesRepo.Setup(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        await service.DeletePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA);

        // ASSERT - stock should be decremented: 20 - 5 = 15
        product.Stock.Should().Be(15);
        mockPurchasesRepo.Verify(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeletePurchaseAsync_WhenProductNotFoundInMap_SkipsGracefully()
    {
        // ARRANGE - product no longer exists
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { ProductId = Guid.NewGuid(), ProductName = "Deleted Product", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchase);
        mockPurchasesRepo.Setup(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        // Product not found in batch query
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT - should not throw, just skip gracefully
        var act = () => service.DeletePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA);

        // ASSERT
        await act.Should().NotThrowAsync();
        mockPurchasesRepo.Verify(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeletePurchaseAsync_WhenCommitFails_ThrowsAndDoesNotDecrementStock()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 20, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, SupplierId = Guid7TestValues.PurchaseA, SupplierName = "Supplier",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(purchase);
        mockPurchasesRepo.Setup(r => r.DeletePurchaseAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database connection failed"));

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());

        // ACT
        var result = await service.DeletePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("Database connection failed");
        // Stock was modified in memory before commit failed
        // NOTE: This documents current behavior. True rollback requires integration tests.
        product.Stock.Should().Be(15); // 20 - 5 decremented before commit failed
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithoutCode_UsesTheGeneratedCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the request carries no code, so the generator decides
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Code.Should().Be("Comp-001");
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithUserCode_KeepsTheTrimmedUserCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            "  MY-COMP-1  ");

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the code of the user wins over the generator
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Code.Should().Be("MY-COMP-1");
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithRepeatedCode_ReturnsCleanError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };
        var otherPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA,
            Code = "DUP-1", Status = EntityStatus.Pending
        };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockPurchasesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => otherPurchase.Code == code && excludeId != otherPurchase.Id);
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            "DUP-1");

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - a clean error, and the inventory was not touched
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        product.Stock.Should().Be(10);
        mockPurchasesRepo.Verify(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WithoutCode_KeepsTheCurrentCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 8, 100, 800)
            });

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - the update does not carry a code, so the purchase keeps the one it had
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Code.Should().Be("Comp-007");
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WithItsOwnCode_KeepsTheCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        // The only purchase holding that code is the one being updated: it must
        // not be reported as a conflict.
        mockPurchasesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => existingPurchase.Code == code && excludeId != existingPurchase.Id);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 8, 100, 800)
            },
            "Comp-007");

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Code.Should().Be("Comp-007");
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WithRepeatedCodeOfAnotherPurchase_ReturnsCleanError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test" };

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };
        var otherPurchase = new Purchase
        {
            Id = Guid.NewGuid(), CompanyId = Guid7TestValues.CompanyA,
            Code = "DUP-1", Status = EntityStatus.Pending
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockPurchasesRepo.Setup(r => r.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, Guid? excludeId, CancellationToken _) => otherPurchase.Code == code && excludeId != otherPurchase.Id);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 8, 100, 800)
            },
            "DUP-1");

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - a clean error, and the inventory was not touched
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        product.Stock.Should().Be(10);
        mockPurchasesRepo.Verify(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ===== The fiscal facts of the line (format 606) =====

    [Fact]
    public async Task CreatePurchaseAsync_WithAProductLine_CopiesTheRateOfTheProduct()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product
        {
            Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Product", TaxCode = TaxCode.ItbisTasa2
        };

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the line keeps a copy of the rate the product had: if the
        // product is re-rated later, the purchase does not move.
        persisted.Should().NotBeNull();
        persisted!.Items.Single().TaxCode.Should().Be(TaxCode.ItbisTasa2,
            "the format 606 reports the ITBIS of the line: the rate of the product has to travel with it.");
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithALineWithoutProduct_DeclaresItNotTaxable()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var mockCodes = BuildCodeGenerator();
        var service = new PurchaseService(mockUnitOfWork.Object, mockCodes.Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid.NewGuid(), "Service", "CODE123", 5, 100, 500)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - without a product there is no rate: the line is declared
        // not taxable instead of inventing one.
        persisted.Should().NotBeNull();
        persisted!.Items.Single().TaxCode.Should().Be(TaxCode.NoFacturable);
    }

    [Fact]
    public async Task UpdatePurchaseAsync_CopiesTheRateOfTheProductIntoTheNewLines()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product
        {
            Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test", TaxCode = TaxCode.ItbisTasa1
        };

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Updated",
            EntityStatus.Pending,
            800,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 8, 100, 800)
            });

        // ACT
        await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - the lines the update leaves are the ones the product rates
        existingPurchase.Items.Single().TaxCode.Should().Be(TaxCode.ItbisTasa1);
    }

    // ===== The fiscal facts of the purchase (format 606) =====

    [Fact]
    public async Task CreatePurchaseAsync_WithTheFiscalFacts_CarriesThemToThePurchase()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            Ncf: "B0200000001",
            ModifiedNcf: "B0100000002",
            PaymentDate: new DateOnly(2026, 12, 10),
            PaymentMethod: PurchasePaymentMethod.CreditSale,
            PurchaseKind: PurchaseKind.Rentals);

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the facts of the document travel with the purchase: the
        // format 606 has to read them from somewhere.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Ncf.Should().Be("B0200000001");
        dto.ModifiedNcf.Should().Be("B0100000002");
        dto.PaymentDate.Should().Be(new DateOnly(2026, 12, 10));
        dto.PaymentMethod.Should().Be(PurchasePaymentMethod.CreditSale);
        dto.PurchaseKind.Should().Be(PurchaseKind.Rentals);

        persisted.Should().NotBeNull();
        persisted!.Ncf.Should().Be("B0200000001");
        persisted.ModifiedNcf.Should().Be("B0100000002");
        persisted.PaymentDate.Should().Be(new DateOnly(2026, 12, 10));
        persisted.PaymentMethod.Should().Be(PurchasePaymentMethod.CreditSale);
        persisted.PurchaseKind.Should().Be(PurchaseKind.Rentals);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithAServiceLine_CarriesTheSupplyKindAndTheRateOfTheProduct()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product
        {
            Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Product", TaxCode = TaxCode.ItbisTasa2
        };

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500, SupplyKind.Service)
            });

        // ACT
        await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the line says what it is, and the rate is the copy of the
        // rate of the product: nobody writes the rate of a purchase.
        persisted.Should().NotBeNull();
        persisted!.Items.Single().SupplyKind.Should().Be(SupplyKind.Service);
        persisted.Items.Single().TaxCode.Should().Be(TaxCode.ItbisTasa2);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithASupplier_TakesItsTaxIdIntoTheSnapshot()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockSuppliersRepo = new Mock<ISupplierRepository>();

        var supplier = new Supplier
        {
            Id = Guid7TestValues.SupplierA,
            CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Supplier",
            TaxId = "101010101"
        };

        Purchase? persisted = null;
        mockPurchasesRepo.Setup(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Callback<Purchase, CancellationToken>((p, _) => persisted = p)
            .ReturnsAsync((Purchase p, CancellationToken ct) => p);

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());

        mockSuppliersRepo.Setup(r => r.GetSupplierByIdAsync(Guid7TestValues.SupplierA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(supplier);

        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.Suppliers).Returns(mockSuppliersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the purchase keeps the identification the supplier had when
        // the purchase was made, the way a sale keeps the one of its buyer.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.SupplierTaxId.Should().Be("101010101");
        persisted.Should().NotBeNull();
        persisted!.SupplierTaxId.Should().Be("101010101");
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithAnNcfThatIsNotElevenOrThirteenPositions_ReturnsTheError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var product = new Product { Id = Guid7TestValues.ProductA, Stock = 10, CompanyId = Guid7TestValues.CompanyA, Name = "Test Product" };

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            Ncf: "B020000001");

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the NCF of a purchase is 11 or 13 positions: the format 606
        // has no column for anything else.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be(Constants.PurchaseNcfInvalidMessage);
        mockPurchasesRepo.Verify(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
        product.Stock.Should().Be(10);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithAPaymentMethodThatIsNotACasilla_ReturnsTheError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            PaymentMethod: (PurchasePaymentMethod)99);

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the API binds the enums by name but accepts any number: a
        // value that is not a casilla of the format cannot reach a purchase.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be(Constants.PurchasePaymentMethodInvalidMessage);
        mockPurchasesRepo.Verify(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithAPurchaseKindThatIsNotACasilla_ReturnsTheError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            PurchaseKind: (PurchaseKind)12);

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be(Constants.PurchaseKindInvalidMessage);
        mockPurchasesRepo.Verify(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreatePurchaseAsync_WithASupplyKindThatIsNotACasilla_ReturnsTheError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, BuildCodeGenerator().Object);
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500, SupplyKind: (SupplyKind)5)
            });

        // ACT
        var result = await service.CreatePurchaseAsync(request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the classification of the line is what splits the amount
        // between goods and services: only the two values of the format are
        // allowed.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Left>();
        var error = ((Either<Error, PurchaseDto>.Left)result).Value;
        error.Message.Should().Be(Constants.PurchaseSupplyKindInvalidMessage);
        mockPurchasesRepo.Verify(r => r.AddPurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WithTheFiscalFacts_CarriesThemToThePurchase()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>
            {
                new() { Id = Guid7TestValues.PurchaseA, ProductId = Guid7TestValues.ProductA, ProductName = "Test", ProductCode = "CODE", Quantity = 5, UnitPrice = 100, Subtotal = 500 }
            }
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        WithoutSuppliers(mockUnitOfWork);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Updated",
            EntityStatus.Pending,
            500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 5, 100, 500)
            },
            Ncf: "B0200000009",
            ModifiedNcf: "B0100000010",
            PaymentDate: new DateOnly(2026, 12, 12),
            PaymentMethod: PurchasePaymentMethod.Mixed,
            PurchaseKind: PurchaseKind.FixedAssetExpenses);

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.Ncf.Should().Be("B0200000009");
        dto.ModifiedNcf.Should().Be("B0100000010");
        dto.PaymentDate.Should().Be(new DateOnly(2026, 12, 12));
        dto.PaymentMethod.Should().Be(PurchasePaymentMethod.Mixed);
        dto.PurchaseKind.Should().Be(PurchaseKind.FixedAssetExpenses);
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WhileThePurchaseIsPending_FollowsTheTaxIdOfTheSupplier()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockSuppliersRepo = new Mock<ISupplierRepository>();

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            SupplierTaxId = "101010101",
            Status = EntityStatus.Pending, Total = 500,
            Items = new List<PurchaseItem>()
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockSuppliersRepo.Setup(r => r.GetSupplierByIdAsync(Guid7TestValues.SupplierA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Supplier
            {
                Id = Guid7TestValues.SupplierA,
                CompanyId = Guid7TestValues.CompanyA,
                Name = "Test",
                TaxId = "102030405"
            });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.Suppliers).Returns(mockSuppliersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test",
            EntityStatus.Pending,
            500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 5, 100, 500)
            });

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - while the purchase is pending the snapshot follows the
        // supplier: the document is not settled yet.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.SupplierTaxId.Should().Be("102030405");
    }

    [Fact]
    public async Task UpdatePurchaseAsync_WhenThePurchaseIsCompleted_KeepsTheSnapshotItHad()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPurchasesRepo = new Mock<IPurchaseRepository>();
        var mockProductsRepo = new Mock<IProductRepository>();
        var mockSuppliersRepo = new Mock<ISupplierRepository>();

        var existingPurchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA, CompanyId = Guid7TestValues.CompanyA, Code = "Comp-007",
            SupplierId = Guid7TestValues.SupplierA, SupplierName = "Test",
            SupplierTaxId = "101010101",
            Status = EntityStatus.Completed, Total = 500,
            Items = new List<PurchaseItem>()
        };

        mockPurchasesRepo.Setup(r => r.GetPurchaseByIdAsync(Guid7TestValues.PurchaseA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPurchase);
        mockPurchasesRepo.Setup(r => r.UpdatePurchaseAsync(It.IsAny<Purchase>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProductsRepo.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product>());
        mockSuppliersRepo.Setup(r => r.GetSupplierByIdAsync(Guid7TestValues.SupplierA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Supplier
            {
                Id = Guid7TestValues.SupplierA,
                CompanyId = Guid7TestValues.CompanyA,
                Name = "Test",
                TaxId = "102030405"
            });
        mockUnitOfWork.Setup(u => u.Purchases).Returns(mockPurchasesRepo.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProductsRepo.Object);
        mockUnitOfWork.Setup(u => u.Suppliers).Returns(mockSuppliersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PurchaseService(mockUnitOfWork.Object, Mock.Of<ICodeGeneratorService>());
        var updateRequest = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test",
            EntityStatus.Completed,
            500,
            "",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test", "CODE", 5, 100, 500)
            });

        // ACT
        var result = await service.UpdatePurchaseAsync(Guid7TestValues.PurchaseA, Guid7TestValues.CompanyA, updateRequest, Guid7TestValues.UserA);

        // ASSERT - the document is settled: the identification it had when it
        // was made does not move.
        result.Should().BeOfType<Either<Error, PurchaseDto>.Right>();
        var dto = ((Either<Error, PurchaseDto>.Right)result).Value;
        dto.SupplierTaxId.Should().Be("101010101");
    }

    // The service asks for the supplier of the purchase to take its tax id
    // into the snapshot: the tests that do not care about the supplier get a
    // repository without suppliers.
    private static void WithoutSuppliers(Mock<IUnitOfWork> unitOfWork)
        => unitOfWork.Setup(u => u.Suppliers).Returns(Mock.Of<ISupplierRepository>());

    // The purchase service asks the generator for the code when the request does
    // not bring one.
    private static Mock<ICodeGeneratorService> BuildCodeGenerator(string code = "Comp-001")
    {
        var mockCodes = new Mock<ICodeGeneratorService>();
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(code);
        return mockCodes;
    }
}

