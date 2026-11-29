using EitherWay;
using Volterp.Application.DTOs.AccountingPeriodDtos;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.Services;

/// <summary>The closing of a period: the entry that moves its result into the equity, and the way back.</summary>
public class AccountingPeriodService(IUnitOfWork unitOfWork, IJournalEntryStagerService stager) : IAccountingPeriodService
{
    private const string EquityAccountCode = "3001";

    public async Task<PagedResult<AccountingPeriodDto>> GetAllAsync(int pageNumber, int pageSize, Guid companyId,
        CancellationToken ct = default)
    {
        var periods = await unitOfWork.AccountingPeriods.GetAllPeriodsAsync(companyId, pageNumber, pageSize, ct);
        return periods.MapTo<AccountingPeriod, AccountingPeriodDto>();
    }

    public async Task<Either<Error, AccountingPeriodDto?>> GetByIdAsync(Guid id, Guid companyId,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async periodId => Either<Error, AccountingPeriod?>.ToRight(
                await unitOfWork.AccountingPeriods.GetPeriodByIdAsync(periodId, ct)))
            // The period of another company does not exist for this caller.
            .Map(period => period is not null && period.CompanyId == companyId ? period : null)
            .Map(period => period?.MapTo<AccountingPeriod, AccountingPeriodDto>())
            .Run();
    }

    public async Task<Either<Error, AccountingPeriodDto>> CreateAsync(CreateAccountingPeriodRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateAccountingPeriodRequest>
            .FromRight(request)
            .Ensure(r => r.From != default && r.To != default,
                new Error(Constants.AccountingPeriodRangeRequiredMessage))
            .Ensure(r => r.From <= r.To, new Error(Constants.AccountingPeriodRangeInvalidMessage))
            .Map(r => r.Project())
            .Map(period =>
            {
                period.CompanyId = companyId;
                if (userId.HasValue) period.SetCreatedBy(userId.Value);
                return period;
            })
            .FlatMap(async period => await unitOfWork.AccountingPeriods
                    .GetPeriodByRangeAsync(companyId, period.From, period.To, ct) is not null
                // The window of a period is unique per company.
                ? Either<Error, AccountingPeriod>.ToLeft(new Error(Constants.AccountingPeriodAlreadyExistsMessage))
                : Either<Error, AccountingPeriod>.ToRight(period))
            .FlatMap(async period => await unitOfWork.AccountingPeriods
                    .GetOverlappingPeriodsAsync(companyId, period.From, period.To, ct) is { Count: > 0 } overlapping
                // The periods of a company partition the timeline: two of them cannot share a day.
                ? Either<Error, AccountingPeriod>.ToLeft(new Error(string.Format(
                    Constants.AccountingPeriodOverlapsMessage, overlapping[0].From, overlapping[0].To)))
                : Either<Error, AccountingPeriod>.ToRight(period))
            .FlatMap(async period =>
            {
                await unitOfWork.AccountingPeriods.AddPeriodAsync(period, ct);
                await unitOfWork.CommitAsync(ct);
                return period;
            }, ex => new Error(ex.Message))
            .Map(period => period.MapTo<AccountingPeriod, AccountingPeriodDto>())
            .Run();
    }

    public async Task<Either<Error, AccountingPeriodDto>> CloseAsync(Guid id, Guid companyId, Guid? userId,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async periodId => Either<Error, AccountingPeriod?>.ToRight(
                await unitOfWork.AccountingPeriods.GetPeriodByIdAsync(periodId, ct)))
            .Ensure(period => period is not null && period.CompanyId == companyId,
                new Error(Constants.AccountingPeriodNotFoundMessage))
            .Map(period => period!)
            .Ensure(period => period.Status == AccountingPeriodStatus.Open,
                new Error(Constants.AccountingPeriodAlreadyClosedMessage))
            .FlatMap(async period => await StageTheClosingEntryAsync(period, companyId, userId, ct) is { } error
                ? Either<Error, AccountingPeriod>.ToLeft(error)
                : Either<Error, AccountingPeriod>.ToRight(period))
            .FlatMap(async period =>
            {
                await unitOfWork.AccountingPeriods.UpdatePeriodAsync(period, ct);
                await unitOfWork.CommitAsync(ct);
                return period;
            }, ex => new Error(ex.Message))
            .Map(period => period.MapTo<AccountingPeriod, AccountingPeriodDto>())
            .Run();
    }

    public async Task<Either<Error, AccountingPeriodDto>> ReopenAsync(Guid id, ReopenAccountingPeriodRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async periodId => Either<Error, AccountingPeriod?>.ToRight(
                await unitOfWork.AccountingPeriods.GetPeriodByIdAsync(periodId, ct)))
            .Ensure(period => period is not null && period.CompanyId == companyId,
                new Error(Constants.AccountingPeriodNotFoundMessage))
            .Map(period => period!)
            .Ensure(period => period.Status == AccountingPeriodStatus.Closed,
                new Error(Constants.AccountingPeriodNotClosedMessage))
            .FlatMap(async period => await ReopenThePeriodAsync(period, request, companyId, userId, ct) is { } error
                ? Either<Error, AccountingPeriod>.ToLeft(error)
                : Either<Error, AccountingPeriod>.ToRight(period))
            .FlatMap(async period =>
            {
                await unitOfWork.AccountingPeriods.UpdatePeriodAsync(period, ct);
                await unitOfWork.CommitAsync(ct);
                return period;
            }, ex => new Error(ex.Message))
            .Map(period => period.MapTo<AccountingPeriod, AccountingPeriodDto>())
            .Run();
    }

    /// <summary>
    /// The closing entry: it debits the income, it credits the expense and it moves the
    /// result of the period into the equity. The entry is staged, not committed: the
    /// period and the entry land together.
    /// </summary>
    private async Task<Error?> StageTheClosingEntryAsync(AccountingPeriod period, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        var movements = await unitOfWork.Reports.GetIncomeMovementsAsync(companyId, period.From, period.To, ct);

        if (movements.Count == 0)
            return new Error(Constants.AccountingPeriodNoMovementsMessage);

        var equity = await unitOfWork.Accounts.GetByCodeAsync(companyId, EquityAccountCode, ct);

        if (equity is null)
            return new Error(string.Format(Constants.AccountingPeriodEquityAccountNotFoundMessage,
                EquityAccountCode));

        var lines = new List<CreateJournalLineRequest>();
        var net = 0m;

        foreach (var movement in movements)
        {
            var isIncome = movement.AccountType == AccountType.Income;
            var balance = isIncome ? movement.Credit - movement.Debit : movement.Debit - movement.Credit;
            net += isIncome ? balance : -balance;

            var line = ClosingLine(movement.AccountId, balance, isIncome);

            if (line.Debit > 0m || line.Credit > 0m)
                lines.Add(line);
        }

        if (net != 0m)
            lines.Add(new CreateJournalLineRequest(equity.Id, net < 0m ? -net : 0m, net > 0m ? net : 0m));

        var request = new CreateJournalEntryRequest(
            $"Closing of the period {period.From:yyyy-MM-dd} to {period.To:yyyy-MM-dd}",
            lines,
            period.To,
            JournalEntryStatus.Posted,
            JournalSource.Closing,
            Guid.CreateVersion7(),
            ClosingSourceCode(period));

        var staged = await stager.StageAsync(request, companyId, userId, ct);

        if (staged is Either<Error, JournalEntry>.Left failure)
            return failure.Value;

        var entry = ((Either<Error, JournalEntry>.Right)staged).Value;
        period.Close(DateTime.UtcNow, userId, entry.Id);
        return null;
    }

    /// <summary>The reopening reverses the closing entry: a posted entry is never deleted.</summary>
    private async Task<Error?> ReopenThePeriodAsync(AccountingPeriod period, ReopenAccountingPeriodRequest request,
        Guid companyId, Guid? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return new Error(Constants.AccountingPeriodReopenReasonRequiredMessage);

        if (period.ClosedEntryId is not { } closedEntryId)
            return new Error(Constants.AccountingPeriodClosingEntryNotFoundMessage);

        var entry = await unitOfWork.JournalEntries.GetByIdAsync(closedEntryId, ct);

        if (entry is null)
            return new Error(Constants.AccountingPeriodClosingEntryNotFoundMessage);

        if (entry.Status != JournalEntryStatus.Posted)
            return new Error(Constants.AccountingPeriodClosingEntryAlreadyReversedMessage);

        var reversal = await stager.StageReversalAsync(entry, companyId, userId, ct);

        if (reversal is Either<Error, JournalEntry>.Left failure)
            return failure.Value;

        period.Reopen(DateTime.UtcNow, userId, request.Reason);
        return null;
    }

    // The income is debited and the expense is credited: the account that carries the result goes to zero.
    private static CreateJournalLineRequest ClosingLine(Guid accountId, decimal balance, bool isIncome)
        => isIncome
            ? new CreateJournalLineRequest(accountId, balance > 0m ? balance : 0m, balance < 0m ? -balance : 0m)
            : new CreateJournalLineRequest(accountId, balance < 0m ? -balance : 0m, balance > 0m ? balance : 0m);

    // The attempt has its own identity: the source code carries the range, so the link to the period stays readable.
    private static string ClosingSourceCode(AccountingPeriod period)
        => $"Period {period.From:yyyy-MM-dd}/{period.To:yyyy-MM-dd}";
}
