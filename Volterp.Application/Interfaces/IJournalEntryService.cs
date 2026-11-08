using EitherWay;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;

namespace Volterp.Application.Interfaces;

public interface IJournalEntryService
{
    Task<PagedResult<JournalEntryDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default);
    Task<Either<Error, JournalEntryDto?>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Either<Error, JournalEntryDto>> CreateAsync(CreateJournalEntryRequest request, Guid companyId, Guid? userId, CancellationToken ct = default);

    /// <summary>Stages an entry without committing it: the caller owns the transaction.</summary>
    Task<Either<Error, JournalEntryDto>> CreateUncommittedAsync(CreateJournalEntryRequest request, Guid companyId, Guid? userId, CancellationToken ct = default);

    Task<Either<Error, JournalEntryDto>> UpdateAsync(Guid id, UpdateJournalEntryRequest request, Guid companyId, Guid? userId, CancellationToken ct = default);
    Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default);
    Task<Either<Error, JournalEntryDto>> ReverseAsync(Guid id, Guid companyId, Guid? userId, CancellationToken ct = default);
}
