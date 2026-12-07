using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.ElectronicInvoiceDtos;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

// The journal of the sale: the completion posts the entry and the void
// reverses it. These live apart from the rest of the sale tests because the
// journal is a concern of its own.
public class SaleServiceJournalTests
{
    private static readonly Guid ReceivableAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da1");
    private static readonly Guid SalesAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da2");
    private static readonly Guid TaxPayableAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da3");
    private static readonly Guid VoidEntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da4");

    [Fact]
    public async Task CompleteSaleAsync_PostsTheEntryOfTheSale()
    {
        // ARRANGE
        var sale = PendingSale();
        var harness = BuildHarness(sale);

        // ACT
        var result = await harness.Service.CompleteSaleAsync(
            Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the entry carries the receivable and the sales of the sale
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        harness.Stager.Verify(s => s.StageAsync(
            It.Is<CreateJournalEntryRequest>(r =>
                r.SourceId == Guid7TestValues.SaleA &&
                r.Lines!.Any(l => l.AccountId == ReceivableAccountId && l.Debit == 500m) &&
                r.Lines!.Any(l => l.AccountId == SalesAccountId && l.Credit == 500m)),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteSaleAsync_LeavesTheSalePending_WhenTheEntryCannotBePosted()
    {
        // ARRANGE
        var sale = PendingSale();
        var harness = BuildHarness(sale);
        harness.Stager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToLeft(new Error("The entry cannot be posted.")));

        // ACT
        var result = await harness.Service.CompleteSaleAsync(
            Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the sale stays pending and nothing is written
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        sale.Status.Should().Be(SaleStatus.Pending);
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteSaleAsync_DoesNotPostTheEntryTwice()
    {
        // ARRANGE
        var sale = PendingSale();
        var harness = BuildHarness(sale);

        // ACT
        await harness.Service.CompleteSaleAsync(
            Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var second = await harness.Service.CompleteSaleAsync(
            Guid7TestValues.SaleA, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the second completion is refused and the entry is posted once
        second.Should().BeOfType<Either<Error, SaleDto>.Left>();
        harness.Stager.Verify(s => s.StageAsync(
            It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VoidSaleAsync_ReversesTheEntryAndMarksTheSaleVoided()
    {
        // ARRANGE
        var sale = CompletedSale();
        var harness = BuildHarness(sale, PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise.", AnnulmentType.ProductReturn), Guid7TestValues.UserA);

        // ASSERT - the entry is reversed, the sale is voided and the stock comes back
        result.Should().BeOfType<Either<Error, SaleDto>.Right>();
        sale.Status.Should().Be(SaleStatus.Voided);
        sale.VoidReason.Should().Be("The customer returned the merchandise.");
        sale.VoidedBy.Should().Be(Guid7TestValues.UserA);
        harness.Product.Stock.Should().Be(20);
        harness.Stager.Verify(s => s.StageReversalAsync(
            It.Is<JournalEntry>(e => e.Id == VoidEntryId), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VoidSaleAsync_RefusesAPendingSale()
    {
        // ARRANGE
        var harness = BuildHarness(PendingSale(), PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("Too early.", AnnulmentType.ProductReturn), Guid7TestValues.UserA);

        // ASSERT - only a completed sale can be voided
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        harness.Stager.Verify(s => s.StageReversalAsync(
            It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_RefusesAnAnnulmentTypeThatIsNotOneOfTheTen()
    {
        // ARRANGE
        var harness = BuildHarness(CompletedSale(), PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise.", (AnnulmentType)99), Guid7TestValues.UserA);

        // ASSERT - a type that belongs to no case of the format cannot be filed
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_RefusesWithoutAReason()
    {
        // ARRANGE
        var harness = BuildHarness(CompletedSale(), PostedEntryOfTheSale());

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("  ", AnnulmentType.ProductReturn), Guid7TestValues.UserA);

        // ASSERT - the reason of the void is what tells the taxpayer why
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        harness.UnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VoidSaleAsync_RefusesWhenTheEntryIsNotPosted()
    {
        // ARRANGE
        var harness = BuildHarness(CompletedSale(), PostedEntryOfTheSale(JournalEntryStatus.Draft));

        // ACT
        var result = await harness.Service.VoidSaleAsync(Guid7TestValues.SaleA, Guid7TestValues.CompanyA,
            new VoidSaleRequest("The customer returned the merchandise.", AnnulmentType.ProductReturn), Guid7TestValues.UserA);

        // ASSERT - there is no posted entry to reverse
        result.Should().BeOfType<Either<Error, SaleDto>.Left>();
        harness.Stager.Verify(s => s.StageReversalAsync(
            It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private static (SaleService Service, Mock<IJournalEntryStagerService> Stager,
        Mock<IUnitOfWork> UnitOfWork, Product Product) BuildHarness(Sale sale, JournalEntry? postedEntry = null)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockSales = new Mock<ISaleRepository>();
        var mockProducts = new Mock<IProductRepository>();
        var mockAccounts = new Mock<IAccountRepository>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockStager = new Mock<IJournalEntryStagerService>();

        // The stock the sale reserved is already out of the inventory: the void
        // is what brings it back.
        var product = new Product
        {
            Id = Guid7TestValues.ProductA,
            Stock = 15,
            CompanyId = Guid7TestValues.CompanyA,
            Name = "Test Product"
        };

        mockSales.Setup(r => r.GetSaleByIdAsync(Guid7TestValues.SaleA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sale);
        mockSales.Setup(r => r.UpdateSaleAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockProducts.Setup(r => r.GetProductsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Product> { product });
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "1102", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("1102", ReceivableAccountId));
        mockAccounts.Setup(a => a.GetByCodeAsync(Guid7TestValues.CompanyA, "4011", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Account("4011", SalesAccountId));
        mockJournalEntries
            .Setup(j => j.GetBySourceAsync(Guid7TestValues.CompanyA, JournalSource.Sale, Guid7TestValues.SaleA,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(postedEntry);

        mockStager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Source = JournalSource.Sale
            }));
        mockStager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry { Id = Guid.NewGuid() }));

        mockUnitOfWork.Setup(u => u.Sales).Returns(mockSales.Object);
        mockUnitOfWork.Setup(u => u.Products).Returns(mockProducts.Object);
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // A sale whose company cannot be read stays on the electronic path: the
        // stub answers with a signed document so that the test does not trip
        // over the emission.
        var emissions = new Mock<IElectronicInvoiceService>();
        emissions.Setup(e => e.IssueAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Either<Error, ElectronicInvoiceDto>.Right(
                new ElectronicInvoiceDto { Id = Guid.CreateVersion7(), Status = EcfStatus.Signed }));

        var codes = new Mock<ICodeGeneratorService>();
        codes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Vent-001");

        var service = new SaleService(mockUnitOfWork.Object, emissions.Object,
            Mock.Of<INormalFiscalDocumentService>(), mockStager.Object, codes.Object);

        return (service, mockStager, mockUnitOfWork, product);
    }

    private static Sale PendingSale() => new Sale
    {
        Id = Guid7TestValues.SaleA,
        CompanyId = Guid7TestValues.CompanyA,
        Status = SaleStatus.Pending,
        Code = "Vent-001",
        Total = 500,
        Subtotal = 500,
        Items = new List<SaleItem>
        {
            new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100 }
        }
    };

    private static Sale CompletedSale() => new Sale
    {
        Id = Guid7TestValues.SaleA,
        CompanyId = Guid7TestValues.CompanyA,
        Status = SaleStatus.Completed,
        Code = "Vent-001",
        Total = 500,
        Subtotal = 500,
        Items = new List<SaleItem>
        {
            new() { ProductId = Guid7TestValues.ProductA, ProductName = "Test Product", Quantity = 5, UnitPrice = 100 }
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

    private static Account Account(string code, Guid id) => new()
    {
        Id = id,
        CompanyId = Guid7TestValues.CompanyA,
        Code = code,
        IsPostable = true,
        IsActive = true
    };
}
