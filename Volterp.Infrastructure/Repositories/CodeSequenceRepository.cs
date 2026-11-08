using Microsoft.EntityFrameworkCore;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class CodeSequenceRepository(VolterpDbContext context) : ICodeSequenceRepository
{
    public async Task<int> NextValueAsync(Guid companyId, CodeEntityType entityType, CancellationToken ct = default)
    {
        // The allocation may only survive if the insert that carries the code
        // survives too, so it runs inside the transaction of the unit of work.
        // When the caller did not open one, this is the first write of the flow
        // and it opens it: the unit of work commits it with the insert.
        if (context.Database.CurrentTransaction is null)
            await context.Database.BeginTransactionAsync(ct);

        var now = DateTime.UtcNow;

        // One atomic statement: the row is locked for the duration of it, so two
        // requests can never take the same number. The company is part of the
        // statement because the sequence belongs to the company, not to the caller.
        FormattableString sql = $"""
            INSERT INTO "CodeSequences" ("Id", "CompanyId", "EntityType", "CurrentValue", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {companyId}, {(int)entityType}, 1, {now})
            ON CONFLICT ("CompanyId", "EntityType")
            DO UPDATE SET "CurrentValue" = "CodeSequences"."CurrentValue" + 1,
                          "UpdatedAt" = {now}
            RETURNING "CurrentValue" AS "Value"
            """;

        // A DML statement is not composable, so the row is materialized on the
        // client side; it returns exactly one row, so it costs nothing.
        return await context.Database
            .SqlQuery<int>(sql)
            .AsAsyncEnumerable()
            .SingleAsync(ct);
    }
}
