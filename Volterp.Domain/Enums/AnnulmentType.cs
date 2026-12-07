namespace Volterp.Domain.Enums;

/// <summary>
/// Why a fiscal document was annulled. The value is the casilla of the format
/// 608 where the reason of the annulment goes.
/// Source: "Instructivo Llenado y Remisión del Formato de Envío de Comprobantes
/// Fiscales Anulados (608)", DGII, marzo 2026.
/// </summary>
public enum AnnulmentType
{
    PrePrintedInvoiceDeteriorated = 1,
    PrintingError = 2,
    DefectivePrinting = 3,
    InformationCorrection = 4,
    ProductChange = 5,
    ProductReturn = 6,
    ProductOmission = 7,
    NcfSequenceError = 8,
    CessationOfOperations = 9,
    LossOrTheftOfBooks = 10
}
