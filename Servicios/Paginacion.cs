using HoneyBack.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public static class Paginacion
    {
        public const int TamanoPorDefecto = 20;
        public const int TamanoMaximo = 100;

        /// <summary>La consulta debe llegar con un orden total: sin él, una fila podría repetirse o faltar entre páginas.</summary>
        public static async Task<PaginaDto<TDto>> PaginarAsync<T, TDto>(
            this IOrderedQueryable<T> consulta, int pagina, int? tamano, Func<T, TDto> mapear)
        {
            var tamanoPagina = Math.Clamp(tamano ?? TamanoPorDefecto, 1, TamanoMaximo);
            var total = await consulta.CountAsync();

            // En long para que un número de página enorme no desborde el salto.
            var salto = (long)(pagina - 1) * tamanoPagina;
            var filas = salto >= total
                ? new List<T>()
                : await consulta.Skip((int)salto).Take(tamanoPagina).ToListAsync();

            return new PaginaDto<TDto>(filas.Select(mapear).ToList(), total, pagina, tamanoPagina);
        }
    }
}
