namespace Volterp.Domain.Enums;

/// <summary>
/// What the line of a purchase is: a good or a service. It is what splits the
/// amount of the line between the goods and the services of the format 606.
/// The value is the casilla of the format 606 that carries it.
/// </summary>
public enum SupplyKind
{
    /// <summary>1. Bien</summary>
    Good = 1,

    /// <summary>2. Servicio</summary>
    Service = 2
}
