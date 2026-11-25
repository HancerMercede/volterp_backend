namespace Volterp.Application.DTOs.DashboardDtos;

public record TopProductDto(
    string Name,
    string Category,
    int Sales,
    decimal Value,
    string ImageUrl,
    string RankColor
);
