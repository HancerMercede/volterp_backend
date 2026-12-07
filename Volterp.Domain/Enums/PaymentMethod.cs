namespace Volterp.Domain.Enums;

/// <summary>
/// The form a sale was paid in. The value is the casilla of the format 607
/// where the amount of that form goes, so the report writes it without a map.
/// Source: "Instructivo Llenado y Remisión 607", DGII, diciembre 2025.
/// </summary>
public enum PaymentMethod
{
    Cash = 17,
    ChequeTransferDeposit = 18,
    DebitCreditCard = 19,
    CreditSale = 20,
    GiftVoucher = 21,
    Barter = 22,
    Other = 23
}
