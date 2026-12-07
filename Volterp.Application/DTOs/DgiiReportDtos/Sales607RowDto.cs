namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One line of the format 607: the twenty-three fields of the instructivo, in
/// the order the instructivo gives them.
/// Source: "Instructivo Llenado y Remisión 607", DGII, diciembre 2025.
/// </summary>
public record Sales607RowDto(
    // 1. The RNC, the cedula or the passport of the buyer.
    string? BuyerIdentification,
    // 2. The type of that identification: 1 an RNC, 2 a cedula, 3 a passport or another tax identification.
    string IdentificationType,
    // 3. The fiscal document number (the NCF).
    string DocumentNumber,
    // 4. The fiscal document number a debit or credit note modifies.
    string? ModifiedDocumentNumber,
    // 5. The type of income.
    string? IncomeType,
    // 6. The date of the document.
    DateOnly DocumentDate,
    // 7. The date of the withholding.
    DateOnly? RetentionDate,
    // 8. The amount invoiced, without taxes.
    decimal InvoicedAmount,
    // 9. The ITBIS invoiced.
    decimal ItbisInvoiced,
    // 10. The ITBIS withheld by third parties.
    decimal? ItbisWithheld,
    // 11. The ITBIS perceived.
    decimal? ItbisPerceived,
    // 12. The income tax withheld by third parties.
    decimal? IncomeTaxWithheld,
    // 13. The ISR perceived.
    decimal? IsrPerceived,
    // 14. The selective consumption tax.
    decimal? SelectiveConsumptionTax,
    // 15. The other taxes and fees.
    decimal? OtherTaxes,
    // 16. The legal tip.
    decimal? LegalTipAmount,
    // 17. Cash.
    decimal? CashAmount,
    // 18. Cheque, transfer or deposit.
    decimal? ChequeTransferDepositAmount,
    // 19. Debit or credit card.
    decimal? DebitCreditCardAmount,
    // 20. The sale on credit.
    decimal? CreditSaleAmount,
    // 21. Gift vouchers.
    decimal? GiftVoucherAmount,
    // 22. Barter.
    decimal? BarterAmount,
    // 23. The other forms of sale.
    decimal? OtherSaleFormsAmount);
