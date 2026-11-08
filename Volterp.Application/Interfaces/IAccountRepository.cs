using Volterp.Application.Helpers;
using Volterp.Domain.Entities;

namespace Volterp.Application.Interfaces;

public interface IAccountRepository
{
    Task<PagedResult<Account>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default);
    Task<Account?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Account> AddAccountAsync(Account account, CancellationToken ct = default);
    Task UpdateAccountAsync(Account account, CancellationToken ct = default);
    Task DeleteAccountAsync(Guid id, CancellationToken ct = default);

    /// <summary><paramref name="excludeId"/> skips a row by id so an account can keep its own code on update.</summary>
    Task<bool> ExistsCodeAsync(Guid companyId, string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>The account of a company that owns this code, the code the accountant types.</summary>
    Task<Account?> GetByCodeAsync(Guid companyId, string code, CancellationToken ct = default);

    /// <summary>An account with children cannot be deleted.</summary>
    Task<bool> HasChildrenAsync(Guid companyId, Guid parentId, CancellationToken ct = default);
}
