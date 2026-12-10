namespace Volterp.Domain.Enums;

/// <summary>
/// The form a purchase was paid in. The value is the casilla of the format 606
/// where the form goes, so the report writes it without a map.
/// Source: "Llenado y Envío Formato 606", DGII, febrero 2026.
/// </summary>
public enum PurchasePaymentMethod
{
    /// <summary>1. Efectivo</summary>
    Cash = 1,

    /// <summary>2. Cheques/Transferencias/Depósito</summary>
    ChequeTransferDeposit = 2,

    /// <summary>3. Tarjeta crédito/débito</summary>
    DebitCreditCard = 3,

    /// <summary>4. Compra a crédito</summary>
    CreditSale = 4,

    /// <summary>5. Permuta</summary>
    Barter = 5,

    /// <summary>6. Notas de crédito</summary>
    CreditNote = 6,

    /// <summary>7. Mixto</summary>
    Mixed = 7
}
