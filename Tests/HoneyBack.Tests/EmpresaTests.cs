using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HoneyBack.Models;
using HoneyBack.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HoneyBack.Tests;

public class EmpresaTests(Fabrica fabrica) : IClassFixture<Fabrica>
{
    private const string Base = "/api/Empresa";

    private static async Task<JsonElement> Json(Task<HttpResponseMessage> peticion, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        var respuesta = await peticion;
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == esperado, $"{(int)respuesta.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement;
    }

    private static string Id(JsonElement elemento) => elemento.GetProperty("id").GetString()!;

    private static decimal Saldo(JsonElement resultado, string cuentaId) =>
        resultado.GetProperty("cuentas").EnumerateArray().Single(c => Id(c) == cuentaId).GetProperty("saldo").GetDecimal();

    private static Task<JsonElement> CrearCuenta(HttpClient http, decimal saldo) =>
        Json(http.PostAsJsonAsync($"{Base}/cuentas", new { nombre = "Principal", banco = "Banco", saldo, tipo = "corriente" }));

    private static object Ingreso(decimal monto, string estado, string? cuentaId) =>
        new { fecha = "2026-12-01", cliente = "Cliente", concepto = "Venta", monto, estado, cuentaId };

    private static object Gasto(decimal monto, string categoria, string? cuentaId) =>
        new { fecha = "2026-12-01", proveedor = "Proveedor", concepto = "Compra", monto, categoria, cuentaId };

    private static object Factura(decimal monto) =>
        new { cliente = "Cliente", concepto = "Servicio", monto, fecha = "2026-12-01", vencimiento = "2026-12-31", estado = "pendiente" };

    [Fact]
    public async Task ElSaldoSigueLosIngresosYGastos()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;
        var cuenta = Id(await CrearCuenta(http, 1000));

        var creado = await Json(http.PostAsJsonAsync($"{Base}/ingresos", Ingreso(500, "cobrado", cuenta)));
        var ingreso = Id(creado.GetProperty("ingreso"));
        Assert.Equal(1500, Saldo(creado, cuenta));

        Assert.Equal(1000, Saldo(await Json(http.PutAsJsonAsync($"{Base}/ingresos/{ingreso}", Ingreso(500, "pendiente", cuenta))), cuenta));
        Assert.Equal(1700, Saldo(await Json(http.PutAsJsonAsync($"{Base}/ingresos/{ingreso}", Ingreso(700, "cobrado", cuenta))), cuenta));

        var gasto = await Json(http.PostAsJsonAsync($"{Base}/gastos", Gasto(200, "Nómina", cuenta)));
        Assert.Equal(1500, Saldo(gasto, cuenta));
        Assert.Equal(1700, Saldo(await Json(http.DeleteAsync($"{Base}/gastos/{Id(gasto.GetProperty("gasto"))}")), cuenta));
        Assert.Equal(1000, Saldo(await Json(http.DeleteAsync($"{Base}/ingresos/{ingreso}")), cuenta));

        await Json(http.PostAsJsonAsync($"{Base}/ingresos", Ingreso(0, "cobrado", cuenta)), HttpStatusCode.BadRequest);
        await Json(http.PostAsJsonAsync($"{Base}/gastos", Gasto(10, "Inventada", cuenta)), HttpStatusCode.BadRequest);

        await Json(http.PostAsJsonAsync($"{Base}/ingresos", Ingreso(50, "pendiente", cuenta)));
        await Json(http.DeleteAsync($"{Base}/cuentas/{cuenta}"), HttpStatusCode.NoContent);
        var datos = await Json(http.GetAsync(Base));
        Assert.Empty(datos.GetProperty("cuentas").EnumerateArray());
        Assert.False(datos.GetProperty("ingresos").EnumerateArray().Single().TryGetProperty("cuentaId", out _));
    }

    [Fact]
    public async Task PagarUnaFacturaRegistraElIngresoYLosNumerosNoSeDuplican()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;
        var cuenta = Id(await CrearCuenta(http, 0));

        var primera = await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(100)));
        var segunda = await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(300)));
        Assert.Equal("#0001", primera.GetProperty("numero").GetString());
        Assert.Equal("#0002", segunda.GetProperty("numero").GetString());

        await Json(http.DeleteAsync($"{Base}/facturas/{Id(segunda)}"), HttpStatusCode.NoContent);
        var tercera = await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(300)));
        Assert.Equal("#0002", tercera.GetProperty("numero").GetString());
        await Json(http.DeleteAsync($"{Base}/facturas/{Id(primera)}"), HttpStatusCode.NoContent);
        var cuarta = await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(50)));
        Assert.Equal("#0003", cuarta.GetProperty("numero").GetString());

        var pago = await Json(http.PostAsJsonAsync($"{Base}/facturas/{Id(tercera)}/pagar", new { cuentaId = cuenta }));
        Assert.Equal("pagada", pago.GetProperty("factura").GetProperty("estado").GetString());
        Assert.Equal("cobrado", pago.GetProperty("ingreso").GetProperty("estado").GetString());
        Assert.Equal(Id(pago.GetProperty("ingreso")), pago.GetProperty("factura").GetProperty("ingresoId").GetString());
        Assert.Equal(300, Saldo(pago, cuenta));

        await Json(http.PostAsJsonAsync($"{Base}/facturas/{Id(tercera)}/pagar", new { cuentaId = cuenta }), HttpStatusCode.BadRequest);

        var datos = await Json(http.GetAsync(Base));
        Assert.Equal(2, datos.GetProperty("facturas").GetArrayLength());
        Assert.Equal(1, datos.GetProperty("ingresos").GetArrayLength());
    }

    [Fact]
    public async Task RespetaElIdentificadorDelClienteYRechazaUnoRepetido()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;
        var cuenta = new { id = Guid.NewGuid(), nombre = "Caja", saldo = 0, tipo = "efectivo" };
        Assert.Equal(cuenta.id.ToString(), Id(await Json(http.PostAsJsonAsync($"{Base}/cuentas", cuenta))));
        await Json(http.PostAsJsonAsync($"{Base}/cuentas", cuenta), HttpStatusCode.BadRequest);

        var factura = Id(await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(80))));
        var ingresoId = Guid.NewGuid();
        var pago = await Json(http.PostAsJsonAsync($"{Base}/facturas/{factura}/pagar", new { cuentaId = cuenta.id, ingresoId }));
        Assert.Equal(ingresoId.ToString(), Id(pago.GetProperty("ingreso")));
        Assert.Equal(80, Saldo(pago, cuenta.id.ToString()));
    }

    [Fact]
    public async Task UnUsuarioNoVeNiModificaLosDatosDeOtro()
    {
        var ana = (await fabrica.SesionNuevaAsync()).Http;
        var beto = (await fabrica.SesionNuevaAsync()).Http;
        var cuenta = Id(await CrearCuenta(ana, 1000));
        var factura = Id(await Json(ana.PostAsJsonAsync($"{Base}/facturas", Factura(100))));

        await Json(beto.PutAsJsonAsync($"{Base}/cuentas/{cuenta}", new { nombre = "Ajena", saldo = 0, tipo = "otro" }), HttpStatusCode.NotFound);
        await Json(beto.DeleteAsync($"{Base}/cuentas/{cuenta}"), HttpStatusCode.NotFound);
        await Json(beto.PostAsJsonAsync($"{Base}/facturas/{factura}/pagar", new { }), HttpStatusCode.NotFound);
        await Json(beto.PostAsJsonAsync($"{Base}/ingresos", Ingreso(999, "cobrado", cuenta)), HttpStatusCode.BadRequest);
        await Json(beto.PostAsJsonAsync($"{Base}/gastos", Gasto(999, "Otro", cuenta)), HttpStatusCode.BadRequest);

        Assert.Empty((await Json(beto.GetAsync(Base))).GetProperty("cuentas").EnumerateArray());
        Assert.Equal(1000, Saldo(await Json(ana.GetAsync(Base)), cuenta));

        await Json(fabrica.CreateClient().GetAsync(Base), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ImportarConservaRelacionesYSoloFuncionaUnaVez()
    {
        var http = (await fabrica.SesionNuevaAsync()).Http;
        var cuentaLocal = Guid.NewGuid();
        var ingresoLocal = Guid.NewGuid();
        var datosLocales = new
        {
            configuracion = new
            {
                negocio = new { nombre = "Mi Empresa", tipo = "SAS", rfc = "900123456-1", pais = "Colombia", ciudad = "", tel = "", web = "", correo = "", desc = "" },
                moneda = new { monedaSel = "USD", localeSel = "en-US", showCents = true, showSymbol = true },
            },
            cuentas = new[] { new { id = cuentaLocal, nombre = "Caja", banco = "", saldo = 900m, tipo = "efectivo", createdAt = "2026-01-15T10:00:00.000Z" } },
            ingresos = new[] { new { id = ingresoLocal, fecha = "2026-11-05", cliente = "Cliente", concepto = "Factura #0007 – Servicio", monto = 400m, estado = "cobrado", cuentaId = cuentaLocal } },
            gastos = new[] { new { id = Guid.NewGuid(), fecha = "2026-11-06", proveedor = "", concepto = "Papelería", monto = 30m, categoria = "Otro", cuentaId = Guid.NewGuid() } },
            facturas = new[] { new { id = Guid.NewGuid(), numero = "#0007", cliente = "Cliente", concepto = "Servicio", monto = 400m, fecha = "2026-11-01", vencimiento = "2026-11-30", estado = "pagada", ingresoId = ingresoLocal } },
        };

        var datos = await Json(http.PostAsJsonAsync($"{Base}/importar", datosLocales));
        var cuenta = datos.GetProperty("cuentas").EnumerateArray().Single();
        var ingreso = datos.GetProperty("ingresos").EnumerateArray().Single();
        var factura = datos.GetProperty("facturas").EnumerateArray().Single();

        // El saldo importado ya incluía los movimientos: no se vuelve a sumar.
        Assert.Equal(900, cuenta.GetProperty("saldo").GetDecimal());
        Assert.Equal(Id(cuenta), ingreso.GetProperty("cuentaId").GetString());
        Assert.Equal("#0007", factura.GetProperty("numero").GetString());
        Assert.Equal(Id(ingreso), factura.GetProperty("ingresoId").GetString());
        Assert.False(datos.GetProperty("gastos").EnumerateArray().Single().TryGetProperty("cuentaId", out _));
        Assert.Equal("USD", datos.GetProperty("configuracion").GetProperty("moneda").GetProperty("monedaSel").GetString());

        await Json(http.PostAsJsonAsync($"{Base}/importar", datosLocales), HttpStatusCode.Conflict);
        Assert.Equal("#0008", (await Json(http.PostAsJsonAsync($"{Base}/facturas", Factura(10)))).GetProperty("numero").GetString());
    }

    [Fact]
    public async Task EliminarLaCuentaDelUsuarioNoDejaDatosDeEmpresa()
    {
        var sesion = await fabrica.SesionNuevaAsync();
        var cuenta = Id(await CrearCuenta(sesion.Http, 100));
        await Json(sesion.Http.PostAsJsonAsync($"{Base}/ingresos", Ingreso(10, "cobrado", cuenta)));
        await Json(sesion.Http.PostAsJsonAsync($"{Base}/gastos", Gasto(5, "Renta", cuenta)));
        var factura = Id(await Json(sesion.Http.PostAsJsonAsync($"{Base}/facturas", Factura(20))));
        await Json(sesion.Http.PostAsJsonAsync($"{Base}/facturas/{factura}/pagar", new { cuentaId = cuenta }));
        await Json(sesion.Http.PutAsJsonAsync($"{Base}/configuracion", new
        {
            negocio = new { nombre = "Empresa" },
            moneda = new { monedaSel = "COP", localeSel = "es-CO", showCents = false, showSymbol = true },
        }));

        using var ambito = fabrica.Services.CreateScope();
        Assert.True(await ambito.ServiceProvider.GetRequiredService<IUsuariosService>().EliminarCuentaAsync(sesion.UsuarioId));

        var contexto = ambito.ServiceProvider.GetRequiredService<HoneyBalanceDbContext>();
        var id = sesion.UsuarioId;
        Assert.False(await contexto.EmpresaCuentas.AnyAsync(c => c.UsuarioId == id));
        Assert.False(await contexto.EmpresaIngresos.AnyAsync(i => i.UsuarioId == id));
        Assert.False(await contexto.EmpresaGastos.AnyAsync(g => g.UsuarioId == id));
        Assert.False(await contexto.EmpresaFacturas.AnyAsync(f => f.UsuarioId == id));
        Assert.False(await contexto.EmpresaConfiguraciones.AnyAsync(c => c.UsuarioId == id));
        Assert.False(await contexto.Usuarios.AnyAsync(u => u.UsuarioId == id));
    }
}
