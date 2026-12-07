namespace Volterp.Domain.Enums;

/// <summary>
/// The type of income a sale is. The value is the casilla of the format 607
/// where it goes.
/// Source: "Instructivo Llenado y Remisión 607", DGII, diciembre 2025.
/// </summary>
public enum IncomeType
{
    OperatingIncome = 1,
    FinancialIncome = 2,
    ExtraordinaryIncome = 3,
    RentalsIncome = 4,
    DepreciableAssetSaleIncome = 5,
    OtherIncome = 6
}
