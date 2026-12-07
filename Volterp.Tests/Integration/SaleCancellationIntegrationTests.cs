using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Domain.ValueObjects;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>
/// The void of a completed sale, end to end: the entry is reversed, the stock returns
/// to the inventory and the sale stays visible with its reason and its actor.
/// </summary>
public class SaleCancellationIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    private static readonly object SeedLock = new();
    private static bool _seeded;

    // The API writes the enums as their names; the reader needs the same convention.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private const string VoidReason = "The customer returned the merchandise.";

    public SaleCancellationIntegrationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _factory.EnsureSchemaCreated();

        lock (SeedLock)
        {
            if (!_seeded)
            {
                SeedAsync().GetAwaiter().GetResult();
                _seeded = true;
            }
        }
    }

    private async Task SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();

        db.Companies.AddRange(
            new Company
            {
                Id = Guid7TestValues.CompanyA,
                Name = "Company A",
                TaxId = "TA000000001",
                Address = "1 A Street",
                LegalName = "Company A Legal",
                Email = "a@company.test",
                Phone = "555-0001",
                IsActive = true
            },
            new Company
            {
                Id = Guid7TestValues.CompanyB,
                Name = "Company B",
                TaxId = "TB000000002",
                Address = "2 B Street",
                LegalName = "Company B Legal",
                Email = "b@company.test",
                Phone = "555-0002",
                IsActive = true
            });

        // The completion posts the entry of the sale: the company needs its chart.
        foreach (var companyId in new[] { Guid7TestValues.CompanyA, Guid7TestValues.CompanyB })
        {
            foreach (var account in DefaultChart.CreateFor(companyId))
            {
                account.Id = Guid.CreateVersion7();
                db.Accounts.Add(account);
            }
        }

        await db.SaveChangesAsync();
    }

    private void SetAuth(Guid companyId, Guid userId, string role = "Admin")
    {
        var token = JwtTestHelper.MintToken(_factory, companyId, userId, role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private async Task<Guid> SeedProductAsync(int stock)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();

        var id = Guid.CreateVersion7();
        db.Products.Add(new Product
        {
            Id = id,
            CompanyId = Guid7TestValues.CompanyA,
            Code = $"P-{id:N}",
            Name = "Producto",
            Category = "Bebidas",
            Stock = stock,
            IsActive = true,
            TaxCode = TaxCode.Exento,
            Price = new Money(100m, Currency.DOP)
        });

        await db.SaveChangesAsync();
        return id;
    }

    private async Task<Guid> CreateAndCompleteSaleAsync(Guid productId, int quantity)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();

        var sale = new Sale
        {
            Id = Guid.CreateVersion7(),
            CompanyId = Guid7TestValues.CompanyA,
            Code = $"V-{Guid.CreateVersion7():N}",
            Status = SaleStatus.Pending
        };
        sale.AddItem(productId, "Producto", quantity, 100m, TaxCode.Exento);

        // The creation of the sale reserves the stock: the completion turns the
        // reservation into a sale, it does not deduct it again.
        // Outside a request there is no tenant in the context: the read ignores the filter.
        var product = await db.Products.IgnoreQueryFilters().FirstAsync(item => item.Id == productId);
        product.DeductStock(quantity);

        db.Sales.Add(sale);
        await db.SaveChangesAsync();

        var response = await _client.PutAsync($"/api/sales/{sale.Id}/complete", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "the sale must be completed before it can be voided.");

        return sale.Id;
    }

    private async Task<Sale> ReadTheSaleAsync(Guid saleId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();
        // Outside a request there is no tenant in the context: the read ignores the filter.
        return await db.Sales.IgnoreQueryFilters().AsNoTracking().FirstAsync(sale => sale.Id == saleId);
    }

    private async Task<Product> ReadTheProductAsync(Guid productId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();
        return await db.Products.IgnoreQueryFilters().AsNoTracking().FirstAsync(product => product.Id == productId);
    }

    private async Task<List<JournalEntry>> ReadTheEntriesOfTheSaleAsync(Guid saleId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();

        var original = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking()
            .Include(entry => entry.Lines)
            .FirstOrDefaultAsync(entry => entry.Source == JournalSource.Sale && entry.SourceId == saleId);

        if (original is null)
            return [];

        var mirrors = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking()
            .Include(entry => entry.Lines)
            .Where(entry => entry.ReversesEntryId == original.Id)
            .ToListAsync();

        return [original, .. mirrors];
    }

    [Fact]
    public async Task Void_OfACompletedSale_ReversesTheEntryAndRestoresTheStock()
    {
        // ARRANGE
        var productId = await SeedProductAsync(20);
        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var saleId = await CreateAndCompleteSaleAsync(productId, 5);

        (await ReadTheProductAsync(productId)).Stock.Should().Be(15, "the completion deducts the stock.");

        // ACT
        var response = await _client.PutAsJsonAsync($"/api/sales/{saleId}/void", new { reason = VoidReason, annulmentType = "ProductReturn" });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<SaleDto>(JsonOptions);
        dto.Should().NotBeNull();
        dto!.Status.Should().Be(SaleStatus.Voided);
        dto.VoidReason.Should().Be(VoidReason);
        dto.VoidedBy.Should().Be(Guid7TestValues.UserA);
        dto.VoidedAt.Should().NotBeNull();

        var sale = await ReadTheSaleAsync(saleId);
        sale.Status.Should().Be(SaleStatus.Voided);
        sale.VoidReason.Should().Be(VoidReason);
        sale.VoidedBy.Should().Be(Guid7TestValues.UserA);
        sale.VoidedAt.Should().NotBeNull();

        (await ReadTheProductAsync(productId)).Stock.Should().Be(20, "the void returns the items to the inventory.");

        var entries = await ReadTheEntriesOfTheSaleAsync(saleId);
        entries.Should().ContainSingle(entry => entry.Status == JournalEntryStatus.Reversed,
            "the entry of the sale is reversed, never deleted.");
        entries.Should().ContainSingle(entry => entry.Status == JournalEntryStatus.Posted
            && entry.ReversesEntryId != null, "the mirror of the entry is posted.");
    }

    [Fact]
    public async Task Void_OfAnotherTenantsSale_IsNotFound()
    {
        // ARRANGE - a completed sale of another company
        Guid otherSaleId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();
            var sale = new Sale
            {
                Id = Guid.CreateVersion7(),
                CompanyId = Guid7TestValues.CompanyB,
                Code = $"V-{Guid.CreateVersion7():N}",
                Status = SaleStatus.Completed
            };
            sale.AddItem(Guid.CreateVersion7(), "Producto", 1, 100m, TaxCode.Exento);
            db.Sales.Add(sale);
            await db.SaveChangesAsync();
            otherSaleId = sale.Id;
        }

        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ACT
        var response = await _client.PutAsJsonAsync($"/api/sales/{otherSaleId}/void",
            new { reason = VoidReason, annulmentType = "ProductReturn" });

        // ASSERT - the tenant filter hides the sale of another company
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Sale not found.");
    }

    [Fact]
    public async Task Void_Twice_IsRefused()
    {
        // ARRANGE
        var productId = await SeedProductAsync(20);
        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var saleId = await CreateAndCompleteSaleAsync(productId, 5);

        var first = await _client.PutAsJsonAsync($"/api/sales/{saleId}/void", new { reason = VoidReason, annulmentType = "ProductReturn" });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        // ACT
        var second = await _client.PutAsJsonAsync($"/api/sales/{saleId}/void", new { reason = VoidReason, annulmentType = "ProductReturn" });

        // ASSERT
        second.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await second.Content.ReadAsStringAsync()).Should().Contain("The sale was already voided.");
        (await ReadTheProductAsync(productId)).Stock.Should().Be(20, "the refused void moves no stock.");
    }

    [Fact]
    public async Task Void_WithoutAReason_IsRefused()
    {
        // ARRANGE
        var productId = await SeedProductAsync(20);
        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var saleId = await CreateAndCompleteSaleAsync(productId, 5);

        // ACT
        var response = await _client.PutAsJsonAsync($"/api/sales/{saleId}/void", new { reason = "   ", annulmentType = "ProductReturn" });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The reason of the void is required.");
        (await ReadTheSaleAsync(saleId)).Status.Should().Be(SaleStatus.Completed);
        (await ReadTheProductAsync(productId)).Stock.Should().Be(15, "the refused void moves no stock.");
    }

    [Fact]
    public async Task Void_WithoutTheAdminRole_IsForbidden()
    {
        // ARRANGE
        var productId = await SeedProductAsync(20);
        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var saleId = await CreateAndCompleteSaleAsync(productId, 5);

        SetAuth(Guid7TestValues.CompanyA, Guid7TestValues.UserA, "Contador");

        // ACT
        var response = await _client.PutAsJsonAsync($"/api/sales/{saleId}/void", new { reason = VoidReason, annulmentType = "ProductReturn" });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadTheSaleAsync(saleId)).Status.Should().Be(SaleStatus.Completed);
    }

    // The completion of a sale posts the entry of the journal: the chart of
    // accounts of the company is part of that path.

}
