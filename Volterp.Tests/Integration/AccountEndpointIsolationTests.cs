using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>api/accounts across tenants: the tenant filter, the hierarchy rules and the roles of the endpoint.</summary>
public class AccountEndpointIsolationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    private static readonly object SeedLock = new();
    private static bool _seeded;

    private static readonly Guid AccountA1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da1");
    private static readonly Guid AccountA2 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da2");
    private static readonly Guid AccountB1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5db1");

    public AccountEndpointIsolationTests(ApiFactory factory)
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
                Code = "1102",
                Name = "Cuentas A",
                AccountType = AccountType.Asset
            },
            new Account
            {
                Id = AccountB1,
                CompanyId = Guid7TestValues.CompanyB,
                Code = "1101",
                Name = "Efectivo B",
                AccountType = AccountType.Asset
            });

        await db.SaveChangesAsync();
    }

    private void SetAuth(Guid companyId, Guid userId, string role = "Admin")
    {
        var token = JwtTestHelper.MintToken(_factory, companyId, userId, role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static object Payload(string code, string name, Guid? parentId = null, string accountType = "Asset")
        => new { code, name, accountType, parentId, isPostable = true, isActive = true };

    [Fact]
    public async Task List_DoesNotLeakAnotherTenantsAccounts()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync("/api/accounts");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Contain(AccountB1.ToString());
        body.Should().NotContain(AccountA1.ToString(),
            "the tenant filter must hide the accounts of another company.");
        body.Should().NotContain(AccountA2.ToString(),
            "the tenant filter must hide the accounts of another company.");
    }

    [Fact]
    public async Task GetById_OfAnotherTenant_ReturnsNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounts/{AccountA2}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_OfAnotherTenant_Returns400AccountNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.PutAsJsonAsync($"/api/accounts/{AccountA2}", Payload("1102", "Cuentas A"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Account not found.");
    }

    [Fact]
    public async Task Delete_OfAnotherTenant_Returns400AccountNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid(), "SuperAdmin");

        var response = await _client.DeleteAsync($"/api/accounts/{AccountA2}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Account not found.");
    }

    [Fact]
    public async Task Create_WithAParentOfAnotherTenant_Returns400ParentNotFound()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/accounts", Payload("1101-01", "Hijo", AccountA1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("The parent account not found.");
    }

    [Fact]
    public async Task Create_WithACompanyIdInTheBody_IgnoresItAndUsesTheJwtTenant()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/accounts", new
        {
            code = "1300",
            name = "Compras A",
            accountType = "Asset",
            companyId = Guid7TestValues.CompanyB,
            isPostable = true,
            isActive = true
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("companyId");

        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());
        (await (await _client.GetAsync("/api/accounts")).Content.ReadAsStringAsync())
            .Should().NotContain("Compras A",
                "the tenant comes from the token, never from the body of the request.");
    }

    [Fact]
    public async Task Create_WithoutToken_ReturnsUnauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.PostAsJsonAsync("/api/accounts", Payload("9001", "Sin token"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_WithANonAdminRole_ReturnsForbidden()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid(), "Contador");

        var response = await _client.PostAsJsonAsync("/api/accounts", Payload("9002", "Rol"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
