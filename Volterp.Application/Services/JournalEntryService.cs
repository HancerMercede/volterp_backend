using EitherWay;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.Services;

public class JournalEntryService(IUnitOfWork unitOfWork, IJournalEntryStagerService stager, ICodeGeneratorService codes) : IJournalEntryService
{
    public async Task<PagedResult<JournalEntryDto>> GetAllAsync(int pageNumber, int pageSize,
        CancellationToken ct = default)
    {
        var entries = await unitOfWork.JournalEntries.GetAllAsync(pageNumber, pageSize, ct);
        return entries.MapTo<JournalEntry, JournalEntryDto>();
    }

    public async Task<Either<Error, JournalEntryDto?>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async entryId => Either<Error, JournalEntry?>.ToRight(
                await unitOfWork.JournalEntries.GetByIdAsync(entryId, ct)))
            .Map(entry => entry?.MapTo<JournalEntry, JournalEntryDto>())
            .Run();
    }

    public async Task<Either<Error, JournalEntryDto>> CreateAsync(CreateJournalEntryRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateJournalEntryRequest>
            .FromRight(request)
            // The manual endpoint cannot declare a source: the idempotency slot belongs to the automatic postings.
            .Ensure(r => r.Source == JournalSource.Manual,
                new Error(Constants.JournalEntrySourceMustBeManualMessage))
            .FlatMap(req => stager.StageAsync(req, companyId, userId, ct))
            .FlatMap(async entry =>
            {
                await unitOfWork.CommitAsync(ct);
                return entry;
            }, ex => new Error(ex.Message))
            .Map(entry => entry.MapTo<JournalEntry, JournalEntryDto>())
            .Run();
    }

    public async Task<Either<Error, JournalEntryDto>> CreateUncommittedAsync(CreateJournalEntryRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        var staged = await stager.StageAsync(request, companyId, userId, ct);
        return staged.Map(entry => entry.MapTo<JournalEntry, JournalEntryDto>());
    }

    public async Task<Either<Error, JournalEntryDto>> UpdateAsync(Guid id, UpdateJournalEntryRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        var projected = request.Project();
        projected.BusinessDate = JournalEntry.BusinessDateOf(projected.BusinessDate);

        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .Ensure(_ => request.Status != JournalEntryStatus.Reversed,
                new Error(Constants.JournalEntryCannotBecomeReversedMessage))
            .FlatMap(async entryId => Either<Error, JournalEntry?>.ToRight(
                await unitOfWork.JournalEntries.GetByIdAsync(entryId, ct)))
            .Ensure(entry => entry is not null && entry.CompanyId == companyId,
                new Error(Constants.JournalEntryNotFoundMessage))
            .Map(entry => entry!)
            .Ensure(entry => entry.Status == JournalEntryStatus.Draft,
                new Error(Constants.JournalPostedEntryCannotBeEditedMessage))
            .Ensure(entry => entry.ConcurrencyToken == request.ConcurrencyToken,
                new Error(Constants.JournalEntryWasModifiedMessage))
            .FlatMap(async entry => await stager.ValidateAsync(projected, companyId, ct) is { } error
                ? Either<Error, JournalEntry>.ToLeft(error)
                : Either<Error, JournalEntry>.ToRight(entry))
            .Map(entry =>
            {
                entry.Apply(e => e.MapFrom(projected));
                entry.Lines.Clear();
                foreach (var line in projected.Lines)
                {
                    line.CompanyId = companyId;
                    entry.Lines.Add(line);
                }
                entry.ConcurrencyToken = Guid.NewGuid();
                entry.MarkUpdated();
                if (userId.HasValue) entry.SetUpdatedBy(userId.Value);
                return entry;
            })
            .FlatMap(async entry =>
            {
                await unitOfWork.JournalEntries.UpdateEntryAsync(entry, ct);
                await unitOfWork.CommitAsync(ct);
                return Either<Error, JournalEntry>.ToRight(entry);
            })
            .Map(entry => entry.MapTo<JournalEntry, JournalEntryDto>())
            .Run();
    }

    public async Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async entryId => Either<Error, JournalEntry?>.ToRight(
                await unitOfWork.JournalEntries.GetByIdAsync(entryId, ct)))
            .Ensure(entry => entry is not null && entry.CompanyId == companyId,
                new Error(Constants.JournalEntryNotFoundMessage))
            .Map(entry => entry!)
            .Ensure(entry => entry.Status == JournalEntryStatus.Draft,
                new Error(Constants.JournalPostedEntryCannotBeDeletedMessage))
            .FlatMap(async entry =>
            {
                await unitOfWork.JournalEntries.DeleteEntryAsync(entry.Id, ct);
                await unitOfWork.CommitAsync(ct);
                return Either<Error, JournalEntry>.ToRight(entry);
            })
            .Map(_ => new Unit())
            .Run();
    }

    public async Task<Either<Error, JournalEntryDto>> ReverseAsync(Guid id, Guid companyId, Guid? userId,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async entryId => Either<Error, JournalEntry?>.ToRight(
                await unitOfWork.JournalEntries.GetByIdAsync(entryId, ct)))
            .Ensure(entry => entry is not null && entry.CompanyId == companyId,
                new Error(Constants.JournalEntryNotFoundMessage))
            .Map(entry => entry!)
            .Ensure(entry => entry.Status != JournalEntryStatus.Draft,
                new Error(Constants.JournalOnlyPostedEntriesCanBeReversedMessage))
            .Ensure(entry => entry.Status != JournalEntryStatus.Reversed,
                new Error(Constants.JournalEntryAlreadyReversedMessage))
            .FlatMap(async entry => await unitOfWork.JournalEntries
                    .ExistsSourceAsync(companyId, entry.Source, entry.Id, ct)
                ? Either<Error, JournalEntry>.ToLeft(new Error(Constants.JournalEntryAlreadyReversedMessage))
                : Either<Error, JournalEntry>.ToRight(entry))
            .FlatMap(async entry =>
            {
                var mirror = JournalEntry.ReversalOf(entry, companyId);
                mirror.Code = await codes.NextAsync(companyId, CodeEntityType.JournalEntry, ct);
                mirror.ConcurrencyToken = Guid.NewGuid();
                if (userId.HasValue) mirror.SetCreatedBy(userId.Value);

                entry.Status = JournalEntryStatus.Reversed;
                entry.ConcurrencyToken = Guid.NewGuid();
                entry.MarkUpdated();
                if (userId.HasValue) entry.SetUpdatedBy(userId.Value);

                await unitOfWork.JournalEntries.AddEntryAsync(mirror, ct);
                await unitOfWork.JournalEntries.UpdateEntryAsync(entry, ct);
                await unitOfWork.CommitAsync(ct);
                return Either<Error, JournalEntry>.ToRight(mirror);
            })
            .Map(entry => entry.MapTo<JournalEntry, JournalEntryDto>())
            .Run();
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
}
