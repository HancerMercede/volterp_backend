using EitherWay;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Domain.Entities;

namespace Volterp.Application.Interfaces;

public interface IJournalEntryStagerService
{
    /// <summary>The entry is written but not committed: the document that owns the transaction closes it.</summary>
    Task<Either<Error, JournalEntry>> StageAsync(CreateJournalEntryRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default);

    /// <summary>The reversal of a posted entry is staged without committing: the document that owns the transaction closes it.</summary>
    Task<Either<Error, JournalEntry>> StageReversalAsync(JournalEntry original, Guid companyId,
        Guid? userId, CancellationToken ct = default);

    /// <summary>The rules an entry must obey before it is written.</summary>
    Task<Error?> ValidateAsync(JournalEntry entry, Guid companyId, CancellationToken ct = default);
}
