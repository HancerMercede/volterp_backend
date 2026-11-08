using Volterp.Domain.Enums;

namespace Volterp.Application.Interfaces;

public interface ICodeGeneratorRepository
{
    Task<string> NextAsync(Guid companyId, CodeEntityType entityType, CancellationToken ct = default);
}
