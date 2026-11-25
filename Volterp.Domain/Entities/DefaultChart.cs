using Volterp.Domain.Enums;

namespace Volterp.Domain.Entities;

/// <summary>The only source of the chart: the runtime seeding and the migration seed the same accounts.</summary>
public static class DefaultChart
{
    public sealed record Entry(string Code, string Name, AccountType AccountType);

    public static IReadOnlyList<Entry> Entries { get; } =
    [
        new("1101", "Efectivo y equivalentes", AccountType.Asset),
        new("1102", "Cuentas por cobrar", AccountType.Asset),
        new("1300", "Compras de mercaderías", AccountType.Asset),
        new("2101", "Cuentas por pagar", AccountType.Liability),
        new("2102", "ITBIS por pagar", AccountType.Liability),
        new("3001", "Utilidades retenidas", AccountType.Equity),
        new("4011", "Ventas de mercaderías", AccountType.Income),
        new("5011", "Costo de ventas", AccountType.Expense)
    ];

    public static IEnumerable<Account> CreateFor(Guid companyId, Guid? createdBy = null)
    {
        foreach (var entry in Entries)
        {
            var account = new Account
            {
                CompanyId = companyId,
                Code = entry.Code,
                Name = entry.Name,
                AccountType = entry.AccountType,
                ParentId = null,
                IsPostable = true,
                IsActive = true,
                Notes = null
            };

            if (createdBy.HasValue)
                account.SetCreatedBy(createdBy.Value);

            yield return account;
        }
    }
}
