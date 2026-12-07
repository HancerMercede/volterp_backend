using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.SaleDtos;

/// <summary>
/// The annulment of a sale: the reason the taxpayer writes and the type the
/// format 608 reports.
/// </summary>
public record VoidSaleRequest(string Reason, AnnulmentType AnnulmentType);
