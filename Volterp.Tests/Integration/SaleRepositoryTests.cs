using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Xunit;

namespace Volterp.Tests.Integration;

public class SaleRepositoryTests
{
    [Fact]
    public async Task GetSaleByIdAsync_LoadsTheCompanyOfTheSale()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        var sale = await fixture.Repository.GetSaleByIdAsync(fixture.SaleId);

        sale.Should().NotBeNull();
        sale!.Company.Should().NotBeNull();
        sale.Company.Name.Should().Be("Empresa");
    }

    [Fact]
    public async Task GetSaleByIdAsync_KeepsLoadingTheItems()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        var sale = await fixture.Repository.GetSaleByIdAsync(fixture.SaleId);

        sale.Should().NotBeNull();
        sale!.Items.Should().HaveCount(1);
        sale.Items.First().ProductName.Should().Be("Producto");
    }

    [Fact]
    public async Task GetSalesByStatusAsync_KeepsLoadingTheItems()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        var result = await fixture.Repository.GetSalesByStatusAsync(SaleStatus.Pending, 1, 10);

        result.Items.Should().HaveCount(2);
        result.Items.Should().OnlyContain(s => s.Items.Count == 1);
        result.Items.Select(s => s.Items.First().ProductName).Should().BeEquivalentTo(["Producto", "Otro producto"]);
    }

    [Fact]
    public async Task GetSalesByStatusAsync_WhenThePageIsShorter_ReturnsOnlyTheLinesOfThatSale()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        var result = await fixture.Repository.GetSalesByStatusAsync(SaleStatus.Pending, 1, 1);

        result.Items.Should().HaveCount(1);
        result.RowCount.Should().Be(2);
        result.Items.First().Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetSaleByIdAsync_WhenTheSaleDoesNotExist_ReturnsNull()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        var sale = await fixture.Repository.GetSaleByIdAsync(Guid.CreateVersion7());

        sale.Should().BeNull();
    }

    [Fact]
    public async Task UpdateSaleAsync_OfASaleWithReplacedItems_ReplacesThePersistedLines()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        await fixture.ReplaceTheItemsAsync();

        var persisted = await fixture.ReadThePersistedItemsAsync();

        persisted.Should().ContainSingle("the replaced line is not persisted next to the new one.");
        persisted[0].ProductName.Should().Be("Otro producto");
        persisted[0].Quantity.Should().Be(3);
        persisted[0].UnitPrice.Should().Be(50m);
        persisted[0].Subtotal.Should().Be(150m);
    }

    [Fact]
    public async Task UpdateSaleAsync_PersistsTheHeaderThatMatchesItsLines()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        await fixture.ReplaceTheItemsAsync();

        var persisted = await fixture.ReadThePersistedItemsAsync();
        var header = await fixture.ReadThePersistedHeaderAsync();

        header.Subtotal.Should().Be(SumOfSubtotals(persisted),
            "the header totals the lines that are persisted.");
        header.Itbis.Should().Be(SumOfTaxes(persisted));
        header.Total.Should().Be(SumOfSubtotals(persisted) + SumOfTaxes(persisted));
    }

    [Fact]
    public async Task GetSaleByIdAsync_AfterAReplacingUpdate_ReturnsOnlyTheCurrentLines()
    {
        await using var fixture = new SaleFixture();
        await fixture.InitializeAsync();

        await fixture.ReplaceTheItemsAsync();

        var sale = await fixture.ReadThroughTheReadPathAsync();

        sale.Should().NotBeNull();
        sale!.Items.Should().ContainSingle("the read path answers with the lines the sale has now.");
        sale.Items.First().ProductName.Should().Be("Otro producto");
        sale.Total.Should().Be(SumOfSubtotals(sale.Items) + SumOfTaxes(sale.Items));
    }

    private static decimal SumOfSubtotals(IEnumerable<SaleItem> items) => items.Sum(item => item.Subtotal);

    private static decimal SumOfTaxes(IEnumerable<SaleItem> items)
        => decimal.Round(items.Sum(item => decimal.Round(item.Subtotal * EcfTaxRates.FractionOf(item.TaxCode), 2)), 2);

    private sealed class SaleFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly VolterpDbContext _context;

        public SaleFixture()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseSqlite(_connection)
                .Options;

            _context = new VolterpDbContext(options);
        }

        public Guid SaleId { get; private set; }
        public SaleRepository Repository { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _context.Database.EnsureCreatedAsync();

            var companyId = Guid.CreateVersion7();
            _context.Companies.Add(new Company
            {
                Id = companyId,
                Name = "Empresa",
                TaxId = "130862346",
                Address = "Dirección",
                LegalName = "Empresa SRL",
                Phone = "8090000000",
                Email = "empresa@test.com"
            });

            var sale = new Sale
            {
                Id = Guid.CreateVersion7(),
                CompanyId = companyId,
                Status = SaleStatus.Pending,
                Code = "V-0001"
            };
            sale.AddItem(Guid.CreateVersion7(), "Producto", 2, 100m, TaxCode.ItbisTasa1);

            var otherSale = new Sale
            {
                Id = Guid.CreateVersion7(),
                CompanyId = companyId,
                Status = SaleStatus.Pending,
                Code = "V-0002"
            };
            otherSale.AddItem(Guid.CreateVersion7(), "Otro producto", 1, 50m, TaxCode.ItbisTasa1);

            _context.Sales.Add(sale);
            _context.Sales.Add(otherSale);
            await _context.SaveChangesAsync();

            // The seeded sale belongs to the database, not to this tracker: the
            // read path must find it the way a request scope finds it.
            _context.ChangeTracker.Clear();

            SaleId = sale.Id;
            Repository = new SaleRepository(_context);
        }

        /// <summary>The update a pending sale receives when its lines are replaced.</summary>
        public async Task ReplaceTheItemsAsync()
        {
            var sale = await Repository.GetSaleByIdAsync(SaleId);

            sale!.Items = new List<SaleItem>
            {
                new()
                {
                    ProductId = Guid.CreateVersion7(),
                    ProductName = "Otro producto",
                    Quantity = 3,
                    UnitPrice = 50m,
                    Subtotal = 150m,
                    TaxCode = TaxCode.NoFacturable
                }
            };
            sale.CalculateTotals();

            await Repository.UpdateSaleAsync(sale);
            await _context.SaveChangesAsync();
        }

        public async Task<List<SaleItem>> ReadThePersistedItemsAsync()
        {
            _context.ChangeTracker.Clear();
            return await _context.SaleItems.Where(item => item.SaleId == SaleId).ToListAsync();
        }

        public async Task<Sale> ReadThePersistedHeaderAsync()
        {
            _context.ChangeTracker.Clear();
            return await _context.Sales.FirstAsync(sale => sale.Id == SaleId);
        }

        public async Task<Sale?> ReadThroughTheReadPathAsync()
        {
            _context.ChangeTracker.Clear();
            return await Repository.GetSaleByIdAsync(SaleId);
        }

        public async ValueTask DisposeAsync()
        {
            await _context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
