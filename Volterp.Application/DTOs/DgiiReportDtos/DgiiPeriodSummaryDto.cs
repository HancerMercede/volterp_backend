namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The summary of a period: what the taxpayer files to the DGII and what is
/// missing to file it.
/// It carries the taxpayer that files, the period, the three formats with
/// the count of records their file carries and the name of that file, and
/// what stayed out of the file: the purchases and the electronic documents
/// the taxpayer received that the Office Virtual would reject, with the
/// reason of each one.
/// </summary>
public record DgiiPeriodSummaryDto(
    // The RNC (or the cedula) of the taxpayer that files the period.
    string TaxpayerRnc,
    // The year of the period.
    int Year,
    // The month of the period.
    int Month,
    // The three formats of the period: 607, 608 and 606.
    IReadOnlyList<DgiiFormatFileDto> Formats,
    // What is missing to file the period.
    DgiiPeriodMissingDto Missing);
