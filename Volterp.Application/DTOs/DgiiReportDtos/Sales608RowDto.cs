namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One line of the format 608: the number of the annulled document, the day
/// it was issued and the type of the annulment.
/// </summary>
public record Sales608RowDto(
    string DocumentNumber,
    DateOnly DocumentDate,
    string AnnulmentType);
