using Volterp.Domain.Enums;

namespace Volterp.Application.Interfaces;

public interface ICodeSequenceService
{
    Task<int> NextValueAsync(Guid companyId, CodeEntityType entityType, CancellationToken ct = default);
}
