namespace Volterp.Domain.ValueObjects;

/// <summary>The rounding rule of the ledger: two decimals, half to even, the same rule the sale totals already use.</summary>
public static class LedgerAmount
{
    public static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.ToEven);
}
