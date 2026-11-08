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

        return await FindAccountErrorAsync(entry, companyId, ct);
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

    /// <summary>A source document produces at most one entry; a manual entry has no source to collide with.</summary>
    private async Task<bool> SourceIsTakenAsync(JournalEntry entry, Guid companyId, CancellationToken ct)
        => entry.SourceId.HasValue
            && await unitOfWork.JournalEntries.ExistsSourceAsync(companyId, entry.Source, entry.SourceId, ct);
}
