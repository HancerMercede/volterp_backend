using EitherWay;
using Volterp.Application.DTOs.AccountDtos;
using Volterp.Application.Exceptions.AppErrors;

namespace Volterp.Application.Interfaces;

public interface IAccountService
{
    Task<PagedResult<AccountDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default);
    Task<Either<Error, AccountDto?>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Either<Error, AccountDto>> CreateAsync(CreateAccountRequest request, Guid companyId, Guid? userId, CancellationToken ct = default);
    Task<Either<Error, AccountDto>> UpdateAsync(Guid id, UpdateAccountRequest request, Guid companyId, Guid? userId, CancellationToken ct = default);
    Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default);
}
