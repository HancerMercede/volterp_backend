namespace Volterp.Application.DTOs.AccountingPeriodDtos;

/// <summary>The reason a closed period is reopened: the audit trail of the correction.</summary>
public record ReopenAccountingPeriodRequest(string Reason);
