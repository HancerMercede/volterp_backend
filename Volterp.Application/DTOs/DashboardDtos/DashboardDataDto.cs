namespace Volterp.Application.DTOs.DashboardDtos;

public record DashboardDataDto(
    decimal Ventas,
    decimal Compras,
    int Clientes,
    decimal Utilidad,
    decimal? VentasChangePercent,
    decimal? ComprasChangePercent,
    decimal? ClientesChangePercent,
    decimal? UtilidadChangePercent);
