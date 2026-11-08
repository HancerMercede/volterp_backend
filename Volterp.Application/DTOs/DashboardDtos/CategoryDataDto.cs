namespace Volterp.Application.DTOs.DashboardDtos;

public record CategoryDataDto(
    string Name,
    int Percent,
    string Color,
    // The amount of the category inside the window: the donut total comes from the
    // response, the client never hardcodes it.
    decimal Total
);
