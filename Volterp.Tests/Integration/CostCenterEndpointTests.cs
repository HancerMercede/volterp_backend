using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>
/// api/cost-centers across tenants: the cost centres of the company and the
/// label that a line of the journal carries.
/// </summary>
[Collection("VolterpApiFactory")]
public class CostCenterEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    private static readonly object SeedLock = new();
    private static bool _seeded;

    private static readonly Guid CostCenterA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee1");
    private static readonly Guid CostCenterB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee2");
    private static readonly Guid CostCenterWithLines = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee3");
    private static readonly Guid CostCenterClosed = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee5");
    private static readonly Guid CostCenterToUpdate = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee6");
    private static readonly Guid CostCenterReversal = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee7");

    private static readonly Guid AccountA1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ef1");
    private static readonly Guid AccountA2 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ef2");
    private static readonly Guid AccountB1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ef3");

    public CostCenterEndpointTests(ApiFactory factory)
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

        db.CostCenters.AddRange(
            new CostCenter
            {
                Id = CostCenterA,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "CC-01",
                Name = "Sucursal norte"
            },
            new CostCenter
            {
                Id = CostCenterB,
                CompanyId = Guid7TestValues.CompanyB,
                Code = "CC-01",
                Name = "Sucursal sur"
            },
            new CostCenter
            {
                Id = CostCenterWithLines,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "CC-02",
                Name = "Sucursal con historial"
            },
            new CostCenter
            {
                Id = CostCenterClosed,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "CC-03",
                Name = "Sucursal cerrada",
                IsActive = false
            },
            new CostCenter
            {
                Id = CostCenterToUpdate,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "CC-04",
                Name = "Sucursal original"
            },
            new CostCenter
            {
                Id = CostCenterReversal,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "CC-05",
                Name = "Sucursal norte"
            });

        await db.SaveChangesAsync();

        // A line of the journal carries a cost centre: that cost centre cannot be deleted.
        var entry = new JournalEntry
        {
            Id = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee4"),
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Ast-901",
            Description = "Venta atribuida",
            Status = JournalEntryStatus.Posted,
            Source = JournalSource.Manual,
            BusinessDate = new DateOnly(2026, 12, 3),
            ConcurrencyToken = Guid.CreateVersion7()
        };

        entry.Lines.Add(new JournalLine
        {
            CompanyId = Guid7TestValues.CompanyA,
            AccountId = AccountA1,
            Debit = 100m,
            CostCenterId = CostCenterWithLines
        });
        entry.Lines.Add(new JournalLine
        {
            CompanyId = Guid7TestValues.CompanyA,
            AccountId = AccountA2,
            Credit = 100m,
            CostCenterId = CostCenterWithLines
        });

        db.JournalEntries.Add(entry);

        await db.SaveChangesAsync();
    }

    private void SetAuth(Guid companyId, Guid userId, string role = "Admin")
    {
        var token = JwtTestHelper.MintToken(_factory, companyId, userId, role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static object Payload(string code, string name, bool isActive = true)
        => new { code, name, isActive, notes = (string?)null };

    // ─────── The cost centres of the company ───────

    [Fact]
    public async Task List_DoesNotLeakAnotherTenantsCostCenters()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync("/api/cost-centers");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Contain(CostCenterB.ToString());
        body.Should().NotContain(CostCenterA.ToString(),
            "the tenant filter must hide the cost centres of another company.");
        body.Should().NotContain(CostCenterWithLines.ToString(),
            "the tenant filter must hide the cost centres of another company.");
    }

    [Fact]
    public async Task GetById_OfAnotherTenant_ReturnsNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/cost-centers/{CostCenterA}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_OfAnotherTenant_Returns400CostCentreNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.PutAsJsonAsync($"/api/cost-centers/{CostCenterA}",
            Payload("CC-01", "Otra empresa"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The cost centre was not found.");
    }

    [Fact]
    public async Task Delete_OfAnotherTenant_Returns400CostCentreNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.DeleteAsync($"/api/cost-centers/{CostCenterA}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The cost centre was not found.");
    }

    [Fact]
    public async Task Create_WithACompanyIdInTheBody_IgnoresItAndUsesTheJwtTenant()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/cost-centers", new
        {
            code = "CC-91",
            name = "Sucursal del token",
            isActive = true,
            companyId = Guid7TestValues.CompanyB
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("companyId");

        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());
        (await (await _client.GetAsync("/api/cost-centers")).Content.ReadAsStringAsync())
            .Should().NotContain("Sucursal del token",
                "the tenant comes from the token, never from the body of the request.");
    }

    [Fact]
    public async Task Create_WithoutToken_ReturnsUnauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.PostAsJsonAsync("/api/cost-centers", Payload("CC-92", "Sin token"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_WithANonAdminRole_ReturnsForbidden()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "Contador");

        var response = await _client.PostAsJsonAsync("/api/cost-centers", Payload("CC-93", "Rol"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ─────── The code belongs to the company ───────

    [Fact]
    public async Task Create_WithADuplicateCodeInTheSameCompany_IsRefused()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/cost-centers", Payload("CC-01", "Duplicado"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The code is already in use.");
    }

    [Fact]
    public async Task Create_WithTheCodeOfAnotherCompany_IsAccepted()
    {
        // The code of the other tenant is not a duplicate: the uniqueness is per company.
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());
        var first = await _client.PostAsJsonAsync("/api/cost-centers", Payload("CC-94", "Propia"));
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());
        var second = await _client.PostAsJsonAsync("/api/cost-centers", Payload("CC-94", "De la otra"));

        second.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Delete_OfACostCentreWithJournalLines_IsRefused()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.DeleteAsync($"/api/cost-centers/{CostCenterWithLines}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .Should().Contain("The cost centre cannot be deleted because it has journal entries.");
    }

    // ─────── The cost centre that a line of the journal carries ───────

    [Fact]
    public async Task TheLineThatCarriesACostCentreOfAnotherCompany_IsRefused()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "SuperAdmin");

        // The line carries the cost centre of the other tenant: the seam does not find it.
        var response = await _client.PostAsJsonAsync("/api/journal-entries", JournalEntryPayload(CostCenterB));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .Should().Contain("One of the cost centres of the entry does not exist in this company.");
    }

    [Fact]
    public async Task TheLineThatCarriesTheCostCentreOfTheCompany_IsAccepted()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.PostAsJsonAsync("/api/journal-entries", JournalEntryPayload(CostCenterA));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).Should().Contain(CostCenterA.ToString());
    }

    [Fact]
    public async Task TheLineThatCarriesAClosedCostCentre_IsRefused()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.PostAsJsonAsync("/api/journal-entries", JournalEntryPayload(CostCenterClosed));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The cost centre CC-03 is not active.");
    }

    [Fact]
    public async Task TheReversalOfAnEntryWhoseCostCentreWasClosedAfterwards_Succeeds()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "SuperAdmin");

        var created = await _client.PostAsJsonAsync("/api/journal-entries", JournalEntryPayload(CostCenterReversal));
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();

        (await _client.PutAsJsonAsync($"/api/cost-centers/{CostCenterReversal}",
                Payload("CC-05", "Sucursal norte", false)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var reversal = await _client.PostAsync($"/api/journal-entries/{id}/reverse", null);

        reversal.StatusCode.Should().Be(HttpStatusCode.Created);
        (await reversal.Content.ReadAsStringAsync()).Should().Contain(CostCenterReversal.ToString());
    }

    [Fact]
    public async Task Update_OfTheCostCentreOfTheCompany_ChangesIt()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.PutAsJsonAsync($"/api/cost-centers/{CostCenterToUpdate}",
            Payload("CC-04", "Sucursal actualizada"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Sucursal actualizada");
    }

    // The line of the debit carries the cost centre; the line of the credit does
    // not, because a cost centre is optional. Both lines carry the same members
    // so the array has one type.
    private static object JournalEntryPayload(Guid costCenterId) => new
    {
        description = "Venta atribuida",
        lines = new[]
        {
            new { accountId = AccountA1, debit = 100m, credit = 0m, costCenterId = (Guid?)costCenterId },
            new { accountId = AccountA2, debit = 0m, credit = 100m, costCenterId = (Guid?)null }
        }
    };
}
