using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The annulled document of a month, as the query reads it: the number of the
/// document, the day it was issued and the type of the annulment.
/// </summary>
public record Sales608SourceDto(
    string DocumentNumber,
    DateOnly DocumentDate,
    AnnulmentType? AnnulmentType);
