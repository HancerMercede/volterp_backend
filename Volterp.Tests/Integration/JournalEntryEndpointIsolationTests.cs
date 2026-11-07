using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>api/journal-entries across tenants: the tenant filter and the roles of the endpoint.</summary>
public class JournalEntryEndpointIsolationTests : IClassFixture<ApiFactory>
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

    private static readonly Guid AccountA1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dc1");
    private static readonly Guid AccountA2 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dc2");
    private static readonly Guid AccountB1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dd1");
    private static readonly Guid EntryA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dc3");
    private static readonly Guid EntryB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dd2");
    private static readonly Guid DraftEntryA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dc4");

    public JournalEntryEndpointIsolationTests(ApiFactory factory)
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

        db.Accounts.AddRange(
            new Account
            {
                Id = AccountA1,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101",
                Name = "Efectivo A",
                AccountType = AccountType.Asset
            },
            new Account
            {
                Id = AccountA2,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                Name = "Ventas A",
                AccountType = AccountType.Income
            },
            new Account
            {
                Id = AccountB1,
                CompanyId = Guid7TestValues.CompanyB,
                Code = "1101",
                Name = "Efectivo B",
                AccountType = AccountType.Asset
            });

        db.JournalEntries.AddRange(
            Entry(EntryA, Guid7TestValues.CompanyA, "Ast-001", AccountA1, AccountA2),
            Entry(EntryB, Guid7TestValues.CompanyB, "Ast-002", AccountB1, AccountB1),
            Entry(DraftEntryA, Guid7TestValues.CompanyA, "Ast-003", AccountA1, AccountA2,
                JournalEntryStatus.Draft));

        await db.SaveChangesAsync();
    }

    private static JournalEntry Entry(Guid id, Guid companyId, string code, Guid debitAccount, Guid creditAccount,
        JournalEntryStatus status = JournalEntryStatus.Posted)
    {
        var entry = new JournalEntry
        {
            Id = id,
            CompanyId = companyId,
            Code = code,
            Description = "Venta",
            Status = status,
            BusinessDate = new DateOnly(2026, 11, 7),
            ConcurrencyToken = Guid.CreateVersion7()
        };

        entry.Lines.Add(new JournalLine
        {
            CompanyId = companyId,
            AccountId = debitAccount,
            Debit = 100m
        });
        entry.Lines.Add(new JournalLine
        {
            CompanyId = companyId,
            AccountId = creditAccount,
            Credit = 100m
        });

        return entry;
    }

    private void SetAuth(Guid companyId, Guid userId, string role = "Admin")
    {
        var token = JwtTestHelper.MintToken(_factory, companyId, userId, role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static object Payload(Guid accountId, Guid creditAccount)
        => new
        {
            description = "Venta",
            businessDate = "2026-11-07",
            status = "Posted",
            source = "Manual",
            lines = new[]
            {
                new { accountId, debit = 100m, credit = 0m },
                new { accountId = creditAccount, debit = 0m, credit = 100m }
            }
        };

    [Fact]
    public async Task List_DoesNotLeakAnotherTenantsEntries()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync("/api/journal-entries");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Contain(EntryB.ToString());
        body.Should().NotContain(EntryA.ToString(),
            "the tenant filter must hide the entries of another company.");
    }

    [Fact]
    public async Task GetById_OfAnotherTenant_ReturnsNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/journal-entries/{EntryA}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_OfAnotherTenant_Returns400EntryNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.PutAsJsonAsync($"/api/journal-entries/{EntryA}", new
        {
            description = "Otra empresa",
            concurrencyToken = Guid.NewGuid(),
            status = "Draft",
            lines = new[]
            {
                new { accountId = AccountB1, debit = 1m, credit = 0m },
                new { accountId = AccountB1, debit = 0m, credit = 1m }
            }
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The journal entry was not found.");
    }

    [Fact]
    public async Task Delete_OfAnotherTenant_Returns400EntryNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.DeleteAsync($"/api/journal-entries/{EntryA}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The journal entry was not found.");
    }

    [Fact]
    public async Task Reverse_OfAnotherTenant_Returns400EntryNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.PostAsync($"/api/journal-entries/{EntryA}/reverse", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The journal entry was not found.");
    }

    [Fact]
    public async Task Create_WithACompanyIdInTheBody_IgnoresItAndUsesTheJwtTenant()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/journal-entries", new
        {
            description = "Venta A",
            businessDate = "2026-11-07",
            status = "Posted",
            source = "Manual",
            companyId = Guid7TestValues.CompanyB,
            lines = new[]
            {
                new { accountId = AccountA1, debit = 50m, credit = 0m },
                new { accountId = AccountA2, debit = 0m, credit = 50m }
            }
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("companyId");

        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());
        (await (await _client.GetAsync("/api/journal-entries")).Content.ReadAsStringAsync())
            .Should().NotContain("Venta A",
                "the tenant comes from the token, never from the body of the request.");
    }

    [Fact]
    public async Task Update_OfADraftEntry_ReplacesItsLinesAndRejectsTheStaleToken()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var before = await _client.GetFromJsonAsync<JournalEntryDto>($"/api/journal-entries/{DraftEntryA}", JsonOptions);
        before.Should().NotBeNull();
        before!.Lines.Should().HaveCount(2);

        var response = await _client.PutAsJsonAsync($"/api/journal-entries/{DraftEntryA}", new
        {
            description = "Venta corregida",
            concurrencyToken = before.ConcurrencyToken,
            status = "Draft",
            businessDate = "2026-11-07",
            lines = new[]
            {
                new { accountId = AccountA1, debit = 250m, credit = 0m },
                new { accountId = AccountA2, debit = 0m, credit = 250m }
            }
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<JournalEntryDto>(JsonOptions);
        updated!.Lines.Should().HaveCount(2, "the lines of the entry are replaced, not merged.");
        updated.Lines.Sum(line => line.Debit).Should().Be(250m);

        var stored = await _client.GetFromJsonAsync<JournalEntryDto>($"/api/journal-entries/{DraftEntryA}", JsonOptions);
        stored!.Lines.Should().HaveCount(2, "the old lines are gone, not duplicated.");

        var stale = await _client.PutAsJsonAsync($"/api/journal-entries/{DraftEntryA}", new
        {
            description = "Venta corregida otra vez",
            concurrencyToken = before.ConcurrencyToken,
            status = "Draft",
            businessDate = "2026-11-07",
            lines = new[]
            {
                new { accountId = AccountA1, debit = 300m, credit = 0m },
                new { accountId = AccountA2, debit = 0m, credit = 300m }
            }
        });

        stale.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await stale.Content.ReadAsStringAsync())
            .Should().Contain("The entry was modified by another user. Reload it and try again.");
    }

    [Fact]
    public async Task Create_WithoutToken_ReturnsUnauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.PostAsJsonAsync("/api/journal-entries", Payload(AccountA1, AccountA2));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_WithANonAdminRole_ReturnsForbidden()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "Contador");

        var response = await _client.PostAsJsonAsync("/api/journal-entries", Payload(AccountA1, AccountA2));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
