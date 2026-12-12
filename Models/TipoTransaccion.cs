namespace HoneyBack.Models;

public enum TipoTransaccion
{
    Ingreso,
    Gasto
}

/// <summary>El tipo se guarda en la base y viaja en la API como texto en minúsculas: "ingreso" o "gasto".</summary>
public static class TipoTransaccionTexto
{
    public static string ATexto(this TipoTransaccion tipo) =>
        tipo == TipoTransaccion.Ingreso ? "ingreso" : "gasto";

    /// <summary>Lee el tipo sin distinguir mayúsculas. Devuelve null si el texto no es un tipo válido.</summary>
    public static TipoTransaccion? Leer(string? texto) => texto?.ToLowerInvariant() switch
    {
        "ingreso" => TipoTransaccion.Ingreso,
        "gasto" => TipoTransaccion.Gasto,
        _ => null
    };

    // Una fila antigua con el tipo vacío no debe tumbar la lista completa del usuario.
    public static TipoTransaccion DesdeBase(string texto) => Leer(texto) ?? TipoTransaccion.Gasto;
}
