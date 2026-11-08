using Microsoft.EntityFrameworkCore;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class AccountingReportRepository(VolterpDbContext context) : 
    IAccountingReportRepository
{
    public async Task<IReadOnlyList<AccountMovementDto>> GetAccountMovementDtosAsync(Guid companyId, DateOnly from,
        DateOnly to, CancellationToken ct = default)
    {
        // The lines are grouped by account first: a scalar key translates on every provider.
        var totals = await context.JournalLines
            .Where(line => line.CompanyId == companyId
                && line.JournalEntry.Status == JournalEntryStatus.Posted
                && line.JournalEntry.BusinessDate >= from
                && line.JournalEntry.BusinessDate <= to)
            .GroupBy(line => line.AccountId)
            .Select(group => new
            {
                AccountId = group.Key,
                Debit = group.Sum(line => line.Debit),
                Credit = group.Sum(line => line.Credit)
            })
            .ToListAsync(ct);

        if (totals.Count == 0)
            return [];

        var ids = totals.Select(total => total.AccountId).ToList();
        var accounts = await context.Accounts
            .Where(account => ids.Contains(account.Id))
            .ToDictionaryAsync(account => account.Id, ct);

        return totals
            .Where(total => accounts.ContainsKey(total.AccountId))
            .Select(total => new AccountMovementDto(
                total.AccountId,
                accounts[total.AccountId].Code,
                accounts[total.AccountId].Name,
                accounts[total.AccountId].AccountType,
                total.Debit,
                total.Credit))
            .ToList();
    }

    public async Task<IReadOnlyList<AccountMovementDto>> GetIncomeMovementsAsync(Guid companyId, DateOnly from,
        DateOnly to, CancellationToken ct = default)
    {
        // The closing entry debits the income accounts: the income statement must not report it.
        var totals = await context.JournalLines
            .Where(line => line.CompanyId == companyId
                && line.JournalEntry.Status == JournalEntryStatus.Posted
                && line.JournalEntry.Source != JournalSource.Closing
                && line.JournalEntry.BusinessDate >= from
                && line.JournalEntry.BusinessDate <= to)
            .GroupBy(line => line.AccountId)
            .Select(group => new
            {
                AccountId = group.Key,
                Debit = group.Sum(line => line.Debit),
                Credit = group.Sum(line => line.Credit)
            })
            .ToListAsync(ct);

        if (totals.Count == 0)
            return [];

        var ids = totals.Select(total => total.AccountId).ToList();
        var accounts = await context.Accounts
            .Where(account => ids.Contains(account.Id)
                && (account.AccountType == AccountType.Income || account.AccountType == AccountType.Expense))
            .ToDictionaryAsync(account => account.Id, ct);

        return totals
            .Where(total => accounts.ContainsKey(total.AccountId))
            .Select(total => new AccountMovementDto(
                total.AccountId,
                accounts[total.AccountId].Code,
                accounts[total.AccountId].Name,
                accounts[total.AccountId].AccountType,
                total.Debit,
                total.Credit))
            .ToList();
    }
}
