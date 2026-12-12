namespace HoneyBack.Servicios
{
    /// <summary>
    /// Error de validación de negocio cuyo mensaje sí puede mostrarse al usuario.
    /// El middleware global lo responde como 400.
    /// </summary>
    public class ReglaNegocioException : Exception
    {
        public ReglaNegocioException(string mensaje) : base(mensaje)
        {
        }
    }
}
