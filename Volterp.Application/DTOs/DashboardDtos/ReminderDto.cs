namespace Volterp.Application.DTOs.DashboardDtos;

public record ReminderDto(
    string Text,
    // A count for the count reminders, the real amount to collect for the receivables one.
    decimal Count,
    string BadgeColor,
    // True when the value is an amount to collect rather than a count of items.
    bool IsAmount = false
);
