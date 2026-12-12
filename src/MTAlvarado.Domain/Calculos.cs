namespace MTAlvarado.Domain;

/// <summary>Reglas de negocio puras, sin dependencias de MVC ni de base de datos (DN01, capa de dominio).</summary>
public static class Calculos
{
    /// <summary>HU-014: duración real entre entrada y salida, admite cruce de medianoche y no descuenta descansos.</summary>
    public static decimal HorasEntre(DateTime entrada, DateTime salida) =>
        salida <= entrada ? 0 : Math.Round((decimal)(salida - entrada).TotalMinutes / 60m, 2);

    /// <summary>HU-010: dos intervalos se solapan si uno empieza antes de que termine el otro.</summary>
    public static bool SeSolapan(DateTime aDesde, DateTime aHasta, DateTime bDesde, DateTime bHasta) =>
        aDesde < bHasta && bDesde < aHasta;

    /// <summary>HU-022: horas y minutos se convierten a horas decimales (1 h 30 min = 1,5 h).</summary>
    public static decimal HorasDecimales(int horas, int minutos) => horas + minutos / 60m;

    /// <summary>HU-008/HU-023: el envío se cobra una sola vez por la distancia facturable.</summary>
    public static decimal CostoEnvio(decimal kmFacturables, decimal tarifaKm) => kmFacturables * tarifaKm;

    /// <summary>HU-018: tarifa ordinaria = base semanal / divisor validado.</summary>
    public static decimal TarifaOrdinaria(decimal baseSemanal, decimal divisor) =>
        divisor <= 0 ? 0 : Math.Round(baseSemanal / divisor, 2);

    /// <summary>
    /// HU-018: horas extra sin doble conteo. Se toma el mayor entre el exceso diario acumulado
    /// y el exceso semanal, de modo que una hora que supera ambos límites se paga una sola vez.
    /// </summary>
    public static decimal HorasExtra(IEnumerable<decimal> horasPorDia, decimal limiteDiario, decimal limiteSemanal)
    {
        var dias = horasPorDia.ToList();
        var excesoDiario = dias.Sum(h => Math.Max(0, h - limiteDiario));
        var excesoSemanal = Math.Max(0, dias.Sum() - limiteSemanal);
        return Math.Max(excesoDiario, excesoSemanal);
    }

    public static string Colones(decimal monto) =>
        "₡" + monto.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("es-CR"));
}
