using EitherWay;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.Services;

public class JournalEntryStagerService(IUnitOfWork unitOfWork, ICodeGeneratorService codes) : IJournalEntryStagerService
{
    public async Task<Either<Error, JournalEntry>> StageAsync(CreateJournalEntryRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateJournalEntryRequest>
            .FromRight(request)
            .Ensure(r => r.Status != JournalEntryStatus.Reversed,
                new Error(Constants.JournalEntryCannotBeReversedMessage))
            .Map(r => r.Project())
            .Map(entry =>
            {
                entry.CompanyId = companyId;
                entry.BusinessDate = JournalEntry.BusinessDateOf(entry.BusinessDate);
                foreach (var line in entry.Lines)
                    line.CompanyId = companyId;
                return entry;
            })
            .FlatMap(async entry => await ValidateAsync(entry, companyId, ct) is { } error
                ? Either<Error, JournalEntry>.ToLeft(error)
                : Either<Error, JournalEntry>.ToRight(entry))
            .FlatMap(async entry => await SourceIsTakenAsync(entry, companyId, ct)
                ? Either<Error, JournalEntry>.ToLeft(new Error(Constants.JournalEntryAlreadyExistsForSourceMessage))
                : Either<Error, JournalEntry>.ToRight(entry))
            .FlatMap(async entry =>
            {
                entry.Code = await codes.NextAsync(companyId, CodeEntityType.JournalEntry, ct);
                entry.ConcurrencyToken = Guid.NewGuid();
                if (userId.HasValue) entry.SetCreatedBy(userId.Value);
                await unitOfWork.JournalEntries.AddEntryAsync(entry, ct);
                return Either<Error, JournalEntry>.ToRight(entry);
            })
            .Run();
    }

    /// <summary>
    /// The reversal of a posted entry: the mirror is written and the original is
    /// flipped, but nothing is committed. The document that owns the transaction
    /// closes it, so a void lands in the same commit as its entry and its stock.
    /// </summary>
    public async Task<Either<Error, JournalEntry>> StageReversalAsync(JournalEntry original, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        // An entry that already has a mirror cannot be reversed twice.
        var mirrorExists = await unitOfWork.JournalEntries
            .ExistsSourceAsync(companyId, original.Source, original.Id, ct);

        return await EitherAsync<Error, JournalEntry>
            .FromRight(original)
            .Ensure(entry => entry.Status != JournalEntryStatus.Draft,
                new Error(Constants.JournalOnlyPostedEntriesCanBeReversedMessage))
            .Ensure(entry => entry.Status != JournalEntryStatus.Reversed,
                new Error(Constants.JournalEntryAlreadyReversedMessage))
            .Ensure(_ => !mirrorExists, new Error(Constants.JournalEntryAlreadyReversedMessage))
            .FlatMap(async entry => await WriteTheReversalAsync(entry, companyId, userId, ct),
                ex => new Error(ex.Message))
            .Run();
    }

    private async Task<JournalEntry> WriteTheReversalAsync(JournalEntry original, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        var mirror = JournalEntry.ReversalOf(original, companyId);
        // The mirror keeps the cost centre of the line it mirrors: the correction stays attributed.
        foreach (var (line, mirrored) in original.Lines.Zip(mirror.Lines))
            mirrored.CostCenterId = line.CostCenterId;
        mirror.Code = await codes.NextAsync(companyId, CodeEntityType.JournalEntry, ct);
        mirror.ConcurrencyToken = Guid.NewGuid();
        if (userId.HasValue) mirror.SetCreatedBy(userId.Value);

        original.Status = JournalEntryStatus.Reversed;
        original.ConcurrencyToken = Guid.NewGuid();
        original.MarkUpdated();
        if (userId.HasValue) original.SetUpdatedBy(userId.Value);

        await unitOfWork.JournalEntries.AddEntryAsync(mirror, ct);
        await unitOfWork.JournalEntries.UpdateEntryAsync(original, ct);

        return mirror;
    }

    public async Task<Error?> ValidateAsync(JournalEntry entry, Guid companyId, CancellationToken ct = default)
    {
        if (entry.Lines.Count < 2)
            return new Error(Constants.JournalEntryNeedsTwoLinesMessage);

        if (entry.Lines.Any(line => line.Debit < 0m || line.Credit < 0m))
            return new Error(Constants.JournalLineCannotCarryNegativeAmountMessage);

        if (entry.Lines.Any(line => line.Debit > 0m && line.Credit > 0m))
            return new Error(Constants.JournalLineCannotCarryBothSidesMessage);

        if (entry.Lines.Any(line => (line.Debit > 0m) == (line.Credit > 0m)))
            return new Error(Constants.JournalLineMustCarryOneSideMessage);

        if (entry.TotalDebit != entry.TotalCredit)
            return new Error(Constants.JournalEntryMustBalanceMessage);

        var accountError = await FindAccountErrorAsync(entry, companyId, ct);

        if (accountError is not null)
            return accountError;

        var costCenterError = await FindCostCenterErrorAsync(entry, companyId, ct);

        if (costCenterError is not null)
            return costCenterError;

        return await FindClosedPeriodErrorAsync(entry, companyId, ct);
    }

    /// <summary>A closed period accepts no new entries.</summary>
    private async Task<Error?> FindClosedPeriodErrorAsync(JournalEntry entry, Guid companyId, CancellationToken ct)
    {
        var isClosed = await unitOfWork.IsDateInClosedPeriodAsync(companyId, entry.BusinessDate, ct);

        return isClosed
            ? new Error(string.Format(Constants.JournalPeriodIsClosedMessage, entry.BusinessDate))
            : null;
    }

    private async Task<Error?> FindAccountErrorAsync(JournalEntry entry, Guid companyId, CancellationToken ct)
    {
        foreach (var accountId in entry.Lines.Select(line => line.AccountId).Distinct())
        {
            var account = await unitOfWork.Accounts.GetByIdAsync(accountId, ct);

            if (account is null || account.CompanyId != companyId)
                return new Error(Constants.JournalAccountNotFoundMessage);

            if (!account.IsPostable)
                return new Error(string.Format(Constants.JournalAccountNotPostableMessage, account.Code));

            if (!account.IsActive)
                return new Error(string.Format(Constants.JournalAccountNotActiveMessage, account.Code));
        }

        return null;
    }

    /// <summary>A line that carries a cost centre needs one that exists in the company and is active.</summary>
    private async Task<Error?> FindCostCenterErrorAsync(JournalEntry entry, Guid companyId, CancellationToken ct)
    {
        var costCenterIds = entry.Lines
            .Where(line => line.CostCenterId.HasValue)
            .Select(line => line.CostCenterId!.Value)
            .Distinct();

        foreach (var costCenterId in costCenterIds)
        {
            var costCenter = await unitOfWork.CostCenters.GetByIdAsync(costCenterId, ct);

            if (costCenter is null || costCenter.CompanyId != companyId)
                return new Error(Constants.JournalCostCenterNotFoundMessage);

            if (!costCenter.IsActive)
                return new Error(string.Format(Constants.JournalCostCenterNotActiveMessage, costCenter.Code));
        }

        return null;
    }

    /// <summary>A source document produces at most one entry; a manual entry has no source to collide with.</summary>
    private async Task<bool> SourceIsTakenAsync(JournalEntry entry, Guid companyId, CancellationToken ct)
        => entry.SourceId.HasValue
            && await unitOfWork.JournalEntries.ExistsSourceAsync(companyId, entry.Source, entry.SourceId, ct);
}
