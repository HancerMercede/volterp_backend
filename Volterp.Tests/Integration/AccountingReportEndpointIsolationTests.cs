using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>api/accounting-reports across tenants: the aggregate must never mix two companies.</summary>
public class AccountingReportEndpointIsolationTests : IClassFixture<ApiFactory>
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

    private static readonly Guid AccountA1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ec1");
    private static readonly Guid AccountA2 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ec2");
    private static readonly Guid AccountB1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ed1");
    private static readonly Guid EntryA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ec3");
    private static readonly Guid EntryB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ed2");
    private static readonly Guid DraftEntryA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ec4");
    private static readonly Guid CompanyC = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee0");
    private static readonly Guid AccountC1 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee1");
    private static readonly Guid AccountC2 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee2");
    private static readonly Guid AccountC3 = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee3");
    private static readonly Guid EntryC = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee4");
    private static readonly Guid ClosingEntryC = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ee5");

    private const string Period = "?from=2026-11-01&to=2026-11-30";

    public AccountingReportEndpointIsolationTests(ApiFactory factory)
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
            },
            new Company
            {
                Id = CompanyC,
                Name = "Company C",
                TaxId = "TC000000003",
                Address = "3 C Street",
                LegalName = "Company C Legal",
                Email = "c@company.test",
                Phone = "555-0003",
                IsActive = true
            });

        db.Accounts.AddRange(
            new Account
            {
                Id = AccountA1,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1102",
                Name = "Cuentas por cobrar A",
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
                Code = "1102",
                Name = "Cuentas por cobrar B",
                AccountType = AccountType.Asset
            },
            new Account
            {
                Id = AccountC1,
                CompanyId = CompanyC,
                Code = "1102",
                Name = "Cuentas por cobrar C",
                AccountType = AccountType.Asset
            },
            new Account
            {
                Id = AccountC2,
                CompanyId = CompanyC,
                Code = "4011",
                Name = "Ventas C",
                AccountType = AccountType.Income
            },
            new Account
            {
                Id = AccountC3,
                CompanyId = CompanyC,
                Code = "3001",
                Name = "Utilidades retenidas C",
                AccountType = AccountType.Equity
            });

        db.JournalEntries.AddRange(
            Entry(EntryA, Guid7TestValues.CompanyA, "Ast-001", AccountA1, AccountA2, 100m),
            Entry(EntryB, Guid7TestValues.CompanyB, "Ast-002", AccountB1, AccountB1, 500m),
            Entry(DraftEntryA, Guid7TestValues.CompanyA, "Ast-003", AccountA1, AccountA2, 300m,
                JournalEntryStatus.Draft),
            Entry(ClosingEntryC, CompanyC, "Ast-005", AccountC2, AccountC3, 300m,
                JournalEntryStatus.Posted, JournalSource.Closing, "Cierre"));

        // Created in October but dated in November: the report window follows the business date.
        var entryDatedInNovember = Entry(EntryC, CompanyC, "Ast-004", AccountC1, AccountC2, 300m);
        entryDatedInNovember.CreatedAt = new DateTime(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc);
        db.JournalEntries.Add(entryDatedInNovember);

        await db.SaveChangesAsync();
    }

    private static JournalEntry Entry(Guid id, Guid companyId, string code, Guid debitAccount, Guid creditAccount,
        decimal amount, JournalEntryStatus status = JournalEntryStatus.Posted,
        JournalSource source = JournalSource.Manual, string description = "Venta")
    {
        var entry = new JournalEntry
        {
            Id = id,
            CompanyId = companyId,
            Code = code,
            Description = description,
            Status = status,
            Source = source,
            BusinessDate = new DateOnly(2026, 11, 7),
            ConcurrencyToken = Guid.CreateVersion7()
        };

        entry.Lines.Add(new JournalLine
        {
            CompanyId = companyId,
            AccountId = debitAccount,
            Debit = amount
        });
        entry.Lines.Add(new JournalLine
        {
            CompanyId = companyId,
            AccountId = creditAccount,
            Credit = amount
        });

        return entry;
    }

    private void SetAuth(Guid companyId, Guid userId, string role = "Admin")
    {
        var token = JwtTestHelper.MintToken(_factory, companyId, userId, role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    [Fact]
    public async Task Balance_OfACompany_EqualsItsOwnEntries()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/balance{Period}");
        var balance = await response.Content.ReadFromJsonAsync<BalanceDto>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        balance.Should().NotBeNull();
        balance!.TotalDebit.Should().Be(100m);
        balance.TotalCredit.Should().Be(100m);
        balance.Difference.Should().Be(0m);
        balance.Accounts.Should().HaveCount(2);
    }

    [Fact]
    public async Task Balance_DoesNotCountTheDraftEntries()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/balance{Period}");
        var balance = await response.Content.ReadFromJsonAsync<BalanceDto>(JsonOptions);

        // A draft entry is not in the ledger yet: its 300 must not be in the totals.
        balance!.TotalDebit.Should().Be(100m);
        balance.TotalCredit.Should().Be(100m);
    }

    [Fact]
    public async Task Balance_DoesNotLeakAnotherTenantsEntries()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/balance{Period}");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Contain("Cuentas por cobrar B");
        body.Should().NotContain("Cuentas por cobrar A",
            "the aggregate must not mix the entries of another company.");
        body.Should().NotContain("Ventas A");
    }

    [Fact]
    public async Task Balance_OfAPeriodWithoutEntries_ReturnsAnEmptyZeroBalance()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync("/api/accounting-reports/balance?from=2020-01-01&to=2020-01-31");
        var balance = await response.Content.ReadFromJsonAsync<BalanceDto>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        balance!.Accounts.Should().BeEmpty();
        balance.TotalDebit.Should().Be(0m);
        balance.TotalCredit.Should().Be(0m);
        balance.Difference.Should().Be(0m);
    }

    [Fact]
    public async Task Balance_WithoutAPeriod_ReturnsBadRequest()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync("/api/accounting-reports/balance");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("from and to are required");
    }

    [Fact]
    public async Task Balance_WithoutToken_ReturnsUnauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.GetAsync($"/api/accounting-reports/balance{Period}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task IncomeStatement_OfACompany_EqualsItsOwnEntries()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/income-statement{Period}");
        var statement = await response.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        statement.Should().NotBeNull();
        statement!.From.Should().Be(new DateOnly(2026, 11, 1));
        statement.To.Should().Be(new DateOnly(2026, 11, 30));
        statement.TotalIncome.Should().Be(100m);
        statement.TotalExpense.Should().Be(0m);
        statement.NetResult.Should().Be(100m);
        statement.Lines.Should().HaveCount(1);
        statement.Lines.Single().Code.Should().Be("4011");
    }

    [Fact]
    public async Task IncomeStatement_DoesNotCountTheDraftEntries()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/income-statement{Period}");
        var statement = await response.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);

        // The draft entry credits 4011 another 300: it is not in the ledger yet.
        statement!.TotalIncome.Should().Be(100m);
        statement.NetResult.Should().Be(100m);
    }

    [Fact]
    public async Task IncomeStatement_DoesNotLeakAnotherTenantsEntries()
    {
        SetAuth(Guid7TestValues.CompanyB, Guid.NewGuid());

        var response = await _client.GetAsync($"/api/accounting-reports/income-statement{Period}");
        var body = await response.Content.ReadAsStringAsync();
        var statement = await response.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        statement!.Lines.Should().BeEmpty();
        body.Should().NotContain("Ventas A");
        body.Should().NotContain("Cuentas por cobrar A");
        body.Should().NotContain("Ventas C");
    }

    [Fact]
    public async Task IncomeStatement_OfAPeriodWithoutEntries_ReturnsAnEmptyZeroStatement()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync("/api/accounting-reports/income-statement?from=2020-01-01&to=2020-01-31");
        var statement = await response.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        statement!.Lines.Should().NotBeNull();
        statement.Lines.Should().BeEmpty();
        statement.TotalIncome.Should().Be(0m);
        statement.TotalExpense.Should().Be(0m);
        statement.NetResult.Should().Be(0m);
    }

    [Fact]
    public async Task IncomeStatement_WithoutAPeriod_ReturnsBadRequest()
    {
        SetAuth(Guid7TestValues.CompanyA, Guid.NewGuid());

        var response = await _client.GetAsync("/api/accounting-reports/income-statement");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("from and to are required");
    }

    [Fact]
    public async Task IncomeStatement_ExcludesTheClosingEntries_WhileTheBalanceCountsThem()
    {
        SetAuth(CompanyC, Guid.NewGuid());

        var incomeResponse = await _client.GetAsync($"/api/accounting-reports/income-statement{Period}");
        var statement = await incomeResponse.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);
        var balanceResponse = await _client.GetAsync($"/api/accounting-reports/balance{Period}");
        var balance = await balanceResponse.Content.ReadFromJsonAsync<BalanceDto>(JsonOptions);

        // The closing entry debits the income account; the income statement must not report it.
        statement!.TotalIncome.Should().Be(300m);
        statement.NetResult.Should().Be(300m);
        statement.Lines.Should().HaveCount(1);
        statement.Lines.Single().Code.Should().Be("4011");

        // The balance still counts it: the closed period ties to the equity the closing moved.
        balance!.TotalDebit.Should().Be(600m);
        balance.TotalCredit.Should().Be(600m);
        balance.Difference.Should().Be(0m);
        balance.Accounts.Should().HaveCount(3);
    }

    [Fact]
    public async Task TheReportWindow_FollowsTheBusinessDate_AndNotTheCreatedDate()
    {
        SetAuth(CompanyC, Guid.NewGuid());

        var balanceResponse = await _client.GetAsync("/api/accounting-reports/balance?from=2026-10-01&to=2026-10-31");
        var balance = await balanceResponse.Content.ReadFromJsonAsync<BalanceDto>(JsonOptions);
        var statementResponse = await _client.GetAsync(
            "/api/accounting-reports/income-statement?from=2026-10-01&to=2026-10-31");
        var statement = await statementResponse.Content.ReadFromJsonAsync<IncomeStatementDto>(JsonOptions);

        // The entry was created in October but its business date is in November.
        balance!.TotalDebit.Should().Be(0m);
        balance.Accounts.Should().BeEmpty();
        statement!.TotalIncome.Should().Be(0m);
        statement.Lines.Should().BeEmpty();
    }

    [Fact]
    public async Task TheTenantComesFromTheToken_AndNotFromTheRequest()
    {
        SetAuth(CompanyC, Guid.NewGuid());

        var response = await _client.GetAsync(
            $"/api/accounting-reports/income-statement{Period}&companyId={Guid7TestValues.CompanyA}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("Ventas A");
    }
}
