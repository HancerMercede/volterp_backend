using Microsoft.EntityFrameworkCore;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class ElectronicInvoiceSequenceRepository(VolterpDbContext context)
    : RepositoryBase<ElectronicInvoiceSequence>(context), IElectronicInvoiceSequenceRepository
{
    public async Task<int> NextSequenceAsync(Guid companyId, EcfDocumentType documentType, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // One atomic statement: the row is locked for the duration of it, so two
        // issuers can never take the same number. The company is part of the
        // statement because the sequence belongs to the issuer, not to the caller.
        FormattableString sql = $"""
            INSERT INTO "ElectronicInvoiceSequences" ("Id", "CompanyId", "DocumentType", "CurrentSequence", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {companyId}, {(int)documentType}, 1, {now})
            ON CONFLICT ("CompanyId", "DocumentType")
            DO UPDATE SET "CurrentSequence" = "ElectronicInvoiceSequences"."CurrentSequence" + 1,
                          "UpdatedAt" = {now}
            RETURNING "CurrentSequence" AS "Value"
            """;

        // The reservation is deliberately outside the caller's transaction: a failed
        // e-CF emission must never reuse the number that was already reserved.
        // A DML statement is not composable, so the row is materialized on the
        // client side; it returns exactly one row, so it costs nothing.
        return await context.Database
            .SqlQuery<int>(sql)
            .AsAsyncEnumerable()
            .SingleAsync(ct);
    }
}
