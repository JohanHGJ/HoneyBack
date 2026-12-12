namespace HoneyBack.Servicios
{
    public enum EstadoRecurso
    {
        Correcto,
        NoEncontrado,
        Ajeno,
        Conflicto
    }

    /// <summary>
    /// Resultado de operar sobre un recurso que pertenece a un usuario.
    /// Ajeno indica que el recurso existe pero es de otro usuario.
    /// </summary>
    public readonly record struct Resultado<T>(EstadoRecurso Estado, T? Valor = default)
    {
        public static implicit operator Resultado<T>(T valor) => new(EstadoRecurso.Correcto, valor);
        public static implicit operator Resultado<T>(EstadoRecurso estado) => new(estado);

        public Resultado<TDestino> Convertir<TDestino>(Func<T, TDestino> convertir) =>
            Estado == EstadoRecurso.Correcto ? convertir(Valor!) : Estado;
    }
}
