using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volterp.Application.DTOs.AccountingPeriodDtos;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>api/accounting-periods across tenants: the periods of a company and the closing they write.</summary>
public class AccountingPeriodEndpointIsolationTests : IClassFixture<ApiFactory>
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

    private static readonly Guid CompanyA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea1");
    private static readonly Guid CompanyB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea2");
    private static readonly Guid CompanyC = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea3");
    private static readonly Guid CompanyD = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea4");
    private static readonly Guid CompanyE = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea5");
    private static readonly Guid CompanyF = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea6");
    private static readonly Guid CompanyG = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea7");
    private static readonly Guid CompanyH = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5ea8");

    private static readonly string Period = "?from=2026-11-01&to=2026-11-30";

    public AccountingPeriodEndpointIsolationTests(ApiFactory factory)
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

        var companies = new[]
        {
            (CompanyA, "TA0000000A1", "Company A"),
            (CompanyB, "TB0000000B1", "Company B"),
            (CompanyC, "TC0000000C1", "Company C"),
            (CompanyD, "TD0000000D1", "Company D"),
            (CompanyE, "TE0000000E1", "Company E"),
            (CompanyF, "TF0000000F1", "Company F"),
            (CompanyG, "TG0000000G1", "Company G"),
            (CompanyH, "TH0000000H1", "Company H")
        };

        foreach (var (id, taxId, name) in companies)
        {
            db.Companies.Add(new Company
            {
                Id = id,
                Name = name,
                TaxId = taxId,
                Address = "1 Street",
                LegalName = $"{name} Legal",
                Email = $"{taxId}@company.test",
                Phone = "555-0001",
                IsActive = true
            });

            foreach (var entry in DefaultChart.Entries)
                db.Accounts.Add(new Account
                {
                    Id = AccountIdOf(id, entry.Code),
                    CompanyId = id,
                    Code = entry.Code,
                    Name = entry.Name,
                    AccountType = entry.AccountType,
                    IsPostable = true,
                    IsActive = true
                });
        }

        await db.SaveChangesAsync();

        // Every company posts a sale: the income of the period is what the closing entry moves.
        foreach (var (id, _, _) in companies)
            db.JournalEntries.Add(Entry(id, AccountIdOf(id, "1101"), AccountIdOf(id, "4011"), 1000m));

        await db.SaveChangesAsync();
    }

    // The id of an account of the seed: the company and the code make it, so the seed and the test agree.
    private static Guid AccountIdOf(Guid companyId, string code)
        => Guid.Parse(companyId.ToString("N")[^8..] + code.PadRight(24, '0'));

    private static JournalEntry Entry(Guid companyId, Guid debitAccount, Guid creditAccount, decimal amount)
    {
        var entry = new JournalEntry
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Code = "Ast-" + companyId.ToString("N")[..6],
            Description = "Venta",
            Status = JournalEntryStatus.Posted,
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

    private async Task<AccountingPeriodDto> CreatePeriodAsync(Guid companyId, string from = "2026-11-01",
        string to = "2026-11-30")
    {
        SetAuth(companyId, Guid.NewGuid());

        var response = await _client.PostAsJsonAsync("/api/accounting-periods", new { from, to });
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<AccountingPeriodDto>(JsonOptions))!;
    }

    [Fact]
    public async Task Close_WritesTheClosingEntry_AndTheIncomeStatementDoesNotReportIt()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyA);
        SetAuth(CompanyA, Guid.NewGuid());

        // ACT
        var response = await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);
        var closed = await response.Content.ReadFromJsonAsync<AccountingPeriodDto>(JsonOptions);

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        closed!.Status.Should().Be(AccountingPeriodStatus.Closed);
        closed.ClosedEntryId.Should().NotBeNull();
        closed.ClosedBy.Should().NotBeNull();

        var entry = await _client.GetFromJsonAsync<JournalEntryDto>(
            $"/api/journal-entries/{closed.ClosedEntryId}", JsonOptions);
        entry!.Source.Should().Be(JournalSource.Closing);
        entry.SourceId.Should().NotBe(period.Id, "the attempt has its own identity.");
        entry.SourceCode.Should().Contain("2026-11-01").And.Contain("2026-11-30",
            "the source code carries the range of the period.");
        entry.Status.Should().Be(JournalEntryStatus.Posted);
        entry.Lines.Should().HaveCount(2, "the income is debited and the result goes to 3001.");
        entry.Lines.Sum(line => line.Debit).Should().Be(entry.Lines.Sum(line => line.Credit),
            "the closing entry balances.");
        entry.Lines.Single(line => line.Credit > 0m).Credit.Should().Be(1000m);

        var stored = await _client.GetFromJsonAsync<AccountingPeriodDto>(
            $"/api/accounting-periods/{period.Id}", JsonOptions);
        stored!.Status.Should().Be(AccountingPeriodStatus.Closed);
        stored.ClosedEntryId.Should().Be(closed.ClosedEntryId,
            "the period keeps the entry that closed it.");
        stored.ClosedBy.Should().Be(closed.ClosedBy);
    }

    [Fact]
    public async Task TheIncomeStatementOfAClosedPeriod_StillReportsTheResultOfThePeriod()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyB);
        SetAuth(CompanyB, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ACT
        var statement = await _client.GetFromJsonAsync<IncomeStatementDto>(
            $"/api/accounting-reports/income-statement{Period}", JsonOptions);

        // ASSERT - the closing entry never reports itself as income.
        statement!.TotalIncome.Should().Be(1000m);
        statement.NetResult.Should().Be(1000m);
        statement.Lines.Should().HaveCount(1);
        statement.Lines.Single().Code.Should().Be("4011");
    }

    [Fact]
    public async Task TheBalanceAfterClosing_StillNetsToZero()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyC);
        SetAuth(CompanyC, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ACT
        var balance = await _client.GetFromJsonAsync<BalanceDto>(
            $"/api/accounting-reports/balance{Period}", JsonOptions);

        // ASSERT
        balance!.TotalDebit.Should().Be(2000m, "the sale and the closing entry.");
        balance.TotalCredit.Should().Be(2000m);
        balance.Difference.Should().Be(0m);
    }

    [Fact]
    public async Task AnEntryDatedInsideAClosedPeriod_IsRejected()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyD);
        SetAuth(CompanyD, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ACT
        var receivable = AccountIdOf(CompanyD, "1102");
        var sales = AccountIdOf(CompanyD, "4011");
        var response = await _client.PostAsJsonAsync("/api/journal-entries", new
        {
            description = "Venta de noviembre",
            businessDate = "2026-11-20",
            status = "Posted",
            source = "Manual",
            lines = new[]
            {
                new { accountId = receivable, debit = 50m, credit = 0m },
                new { accountId = sales, debit = 0m, credit = 50m }
            }
        });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("is closed");
    }

    [Fact]
    public async Task TheSecondClose_IsRefused()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyE);
        SetAuth(CompanyE, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ACT
        var response = await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("already closed");
    }

    [Fact]
    public async Task Reopen_ReversesTheClosingEntry_AndOpensThePeriod()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyF);
        SetAuth(CompanyF, Guid.NewGuid());
        var closeResponse = await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);
        var closed = await closeResponse.Content.ReadFromJsonAsync<AccountingPeriodDto>(JsonOptions);

        // ACT
        var response = await _client.PostAsJsonAsync($"/api/accounting-periods/{period.Id}/reopen",
            new { reason = "El cierre se hizo con el mes equivocado" });
        var reopened = await response.Content.ReadFromJsonAsync<AccountingPeriodDto>(JsonOptions);

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        reopened!.Status.Should().Be(AccountingPeriodStatus.Open);
        reopened.ReopenReason.Should().Be("El cierre se hizo con el mes equivocado");
        reopened.ReopenedAt.Should().NotBeNull();

        var entry = await _client.GetFromJsonAsync<JournalEntryDto>(
            $"/api/journal-entries/{closed!.ClosedEntryId}", JsonOptions);
        entry!.Status.Should().Be(JournalEntryStatus.Reversed,
            "a posted entry is never deleted: it is reversed.");
    }

    [Fact]
    public async Task Reopen_WithoutAnAdmin_IsForbidden()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyG);
        SetAuth(CompanyG, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);
        SetAuth(CompanyG, Guid.NewGuid(), "Vendedor");

        // ACT
        var response = await _client.PostAsJsonAsync($"/api/accounting-periods/{period.Id}/reopen",
            new { reason = "Una corrección" });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Reopen_WithoutAReason_IsRefused()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyH);
        SetAuth(CompanyH, Guid.NewGuid());
        await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);

        // ACT
        var response = await _client.PostAsJsonAsync($"/api/accounting-periods/{period.Id}/reopen",
            new { reason = "  " });

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("reason");
    }

    [Fact]
    public async Task ThePeriodOfAnotherTenant_IsNotReachable()
    {
        // ARRANGE
        var period = await CreatePeriodAsync(CompanyA, "2026-12-01", "2026-12-31");
        SetAuth(CompanyH, Guid.NewGuid());

        // ACT
        var close = await _client.PostAsync($"/api/accounting-periods/{period.Id}/close", null);
        var get = await _client.GetAsync($"/api/accounting-periods/{period.Id}");

        // ASSERT
        close.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await close.Content.ReadAsStringAsync()).Should().Contain("The accounting period was not found.");
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
