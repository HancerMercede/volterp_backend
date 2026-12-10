namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One line of the format 606: the twenty-three fields of the instructivo, in
/// the order the instructivo gives them.
/// The fields the domain does not carry (the withholdings and the other
/// taxes) stay empty: the file is the one that puts a zero in them.
/// Source: "Llenado y Remisión del Formato de Envío de Compras de Bienes y
/// Servicios (606)", DGII, febrero 2026.
/// </summary>
public record Sales606RowDto(
    // 1. The RNC or the cedula of the supplier.
    string? SupplierIdentification,
    // 2. The type of that identification: 1 an RNC, 2 a cedula.
    string IdentificationType,
    // 3. The kind of goods and services bought.
    string? PurchaseKind,
    // 4. The fiscal document number (the NCF).
    string? DocumentNumber,
    // 5. The fiscal document number a debit or credit note modifies.
    string? ModifiedDocumentNumber,
    // 6. The date of the document.
    DateOnly DocumentDate,
    // 7. The date of the payment: empty when the document was not paid.
    DateOnly? PaymentDate,
    // 8. The amount invoiced in services, without taxes.
    decimal ServicesAmount,
    // 9. The amount invoiced in goods, without taxes.
    decimal GoodsAmount,
    // 10. The total invoiced (the services plus the goods).
    decimal TotalAmount,
    // 11. The ITBIS invoiced.
    decimal ItbisInvoiced,
    // 12. The ITBIS withheld.
    decimal? ItbisWithheld,
    // 13. The ITBIS subject to proportionality (Art. 349).
    decimal? ItbisSubjectToProportionality,
    // 14. The ITBIS taken to cost.
    decimal? ItbisTakenToCost,
    // 15. The ITBIS to advance: the Office Virtual computes it as 11 - 14.
    decimal? ItbisToAdvance,
    // 16. The ITBIS perceived in purchases (the format disables it).
    decimal? ItbisPerceivedInPurchases,
    // 17. The type of the income tax withholding.
    string? IncomeTaxWithholdingType,
    // 18. The amount of the income tax withheld.
    decimal? IncomeTaxWithheldAmount,
    // 19. The ISR perceived in purchases (the format disables it).
    decimal? IsrPerceivedInPurchases,
    // 20. The selective consumption tax.
    decimal? SelectiveConsumptionTax,
    // 21. The other taxes and fees.
    decimal? OtherTaxes,
    // 22. The legal tip.
    decimal? LegalTipAmount,
    // 23. The form the purchase was paid in.
    string? PaymentMethod);
