namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One format of a period: the file the taxpayer uploads to the Office
/// Virtual, how many records it carries and the name it has.
/// </summary>
public record DgiiFormatFileDto(
    // The code of the format: 607 (the sales), 608 (the annulled documents)
    // or 606 (the purchases).
    string Format,
    // How many detail lines the file carries.
    int RecordCount,
    // The name the Office Virtual expects for that file.
    string FileName);
