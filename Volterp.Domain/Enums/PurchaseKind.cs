namespace Volterp.Domain.Enums;

/// <summary>
/// The kind of goods and services a purchase is. It classifies the document,
/// not the line: one NCF is one nature, so a purchase that mixes goods and
/// services is split by the accountant into two purchases with two NCFs.
/// The value is the casilla of the format 606 where the kind goes.
/// Source: "Llenado y Envío Formato 606", DGII, febrero 2026.
/// </summary>
public enum PurchaseKind
{
    /// <summary>1. Gastos de personal</summary>
    PersonalExpenses = 1,

    /// <summary>2. Gastos por trabajos, suministros y servicios</summary>
    WorksSuppliesAndServicesExpenses = 2,

    /// <summary>3. Arrendamientos</summary>
    Rentals = 3,

    /// <summary>4. Gastos de activos fijos</summary>
    FixedAssetExpenses = 4,

    /// <summary>5. Gastos de representación</summary>
    RepresentationExpenses = 5,

    /// <summary>6. Otras deducciones admitidas</summary>
    OtherAdmittedDeductions = 6,

    /// <summary>7. Gastos financieros</summary>
    FinancialExpenses = 7,

    /// <summary>8. Gastos extraordinarios</summary>
    ExtraordinaryExpenses = 8,

    /// <summary>9. Compras y gastos que formarán parte del costo de venta</summary>
    PurchasesAndExpensesThatFormPartOfCostOfSale = 9,

    /// <summary>10. Adquisiciones de activos</summary>
    AssetAcquisitions = 10,

    /// <summary>11. Gastos de seguros</summary>
    InsuranceExpenses = 11
}
