using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One line of a purchase, as the query reads it: what it is (a good or a
/// service), the amount it carries and the rate of the ITBIS it was made at.
/// The line keeps a copy of the rate and of the classification, so the
/// purchase does not move if the product is re-rated or reclassified later.
/// </summary>
public record Sales606ItemSourceDto(
    decimal Subtotal,
    SupplyKind SupplyKind,
    TaxCode TaxCode);
