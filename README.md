# HoneyBack

API y servicio de analíticas de HoneyBalance, una aplicación web de finanzas personales y de pequeños negocios pensada para Colombia. El frontend vive en otro repositorio: [HoneyBalance](https://github.com/JohanHGJ/HoneyBalance).

| Carpeta | Contenido |
|---|---|
| raíz | API en ASP.NET Core 8 con Entity Framework Core y PostgreSQL |
| `honeyanalytics/` | Servicio de analíticas en Python (FastAPI, SQLAlchemy, Pandas) |
| `Tests/HoneyBack.Tests/` | Pruebas de integración de la API |
| `infra/compose/` | Docker Compose para levantar todo en local |

## Qué ofrece la API

**Finanzas personales**

- Transacciones: ingresos y gastos con categoría y fecha, y resumen mensual.
- Metas de ahorro: objetivo, fecha límite, avance y estado.
- Entornos personales: resultados guardados de las calculadoras (presupuesto, ahorro por meta, deudas, gastos hormiga, fondo de emergencia y suscripciones).
- Configuración de la cuenta: tema, moneda y formato de fecha.

**Empresa**

Contabilidad básica de un negocio, separada de las finanzas personales del mismo usuario. Todo cuelga de `/api/Empresa`:

- Cuentas (bancos o efectivo) con su saldo.
- Ingresos con estado `cobrado`, `pendiente` o `cancelado`. Solo un ingreso cobrado suma al saldo de su cuenta.
- Gastos por categoría, que restan del saldo de su cuenta.
- Facturas numeradas de forma consecutiva por usuario. Al registrar el cobro la factura queda pagada, se crea el ingreso correspondiente y se acredita la cuenta elegida, todo en una misma transacción.
- Datos del negocio y formato de moneda.

Los saldos los ajusta el servidor: el cliente nunca envía el saldo resultante de un movimiento. `POST /api/Empresa/importar` recibe, una sola vez por usuario, los datos que la aplicación guardaba en el navegador antes de que existiera esta API.

**Cuenta y administración**

- Registro con reCAPTCHA, inicio de sesión con correo o con Google, recuperación y cambio de contraseña, cierre de sesiones y eliminación de la cuenta con todos sus datos.
- Panel de administración: usuarios, roles y mensajes de contacto.
- Analíticas para administradores (servicio `honeyanalytics`): usuarios activos, retención, crecimiento y uso por módulo.

## Arquitectura

```
Navegador
   |
   v
Sitio estático (Angular)  --/api/*-------->  API .NET 8  ------>  PostgreSQL (Neon)
                          --/analytics/*-->  FastAPI  ------------^
```

- La API maneja autenticación, reglas de negocio y persistencia, y emite los JWT.
- El servicio de analíticas solo lee de la misma base y valida el JWT de la API para comprobar que quien consulta es administrador.
- El frontend no accede a la base de datos.

## Roles

| Rol | Acceso |
|---|---|
| Usuario | Sus propios datos personales y de empresa |
| Administrador | Además, el panel de administración: usuarios y mensajes de contacto |
| SuperAdmin | Además, cambiar el rol de otros usuarios |

## Despliegue

Producción corre en Render (plan gratuito) con la base en Neon. Cada push a `main` vuelve a desplegar.

| Servicio de Render | Origen | Comprobación |
|---|---|---|
| `honeyback-api` | `Dockerfile` de la raíz | `GET /health` |
| `honeybalance-analytics` | `honeyanalytics/Dockerfile` | `GET /analytics/health` |

Variables de entorno de la API (los valores viven solo en Render):

| Variable | Uso |
|---|---|
| `ConnectionStrings__conexion` | Cadena de conexión de Neon, en formato Npgsql o como URI `postgresql://` |
| `Jwt__Key` | Clave de firma de los JWT, de 32 caracteres o más |
| `Recaptcha__SecretKey` | Clave secreta de reCAPTCHA para el registro y el formulario de contacto |
| `Resend__ApiKey`, `Resend__FromEmail`, `Resend__FromName` | Envío de correos; sin la clave los correos no se envían |
| `Google__ClientId` | Inicio de sesión con Google |
| `Cors__AllowedOriginsCsv` | Orígenes permitidos, separados por comas |
| `Database__ApplyMigrationsAtStartup` | `true` para aplicar las migraciones pendientes al arrancar. En producción el valor por defecto es `false` |
| `Swagger__Enabled` | `true` para exponer Swagger. En producción el valor por defecto es `false` |

El servicio de analíticas usa `DATABASE_URL` y `JWT_SECRET` (la misma clave que `Jwt__Key`).

`/health` incluye el chequeo `migraciones`: queda en `Degraded` cuando la base no tiene todas las migraciones del código desplegado.

## Desarrollo local

Requiere .NET 8 y una base PostgreSQL. La forma más corta es una rama de Neon:

```bash
dotnet user-secrets set "ConnectionStrings:conexion" "<cadena de la rama>"
dotnet run
```

En desarrollo la API aplica las migraciones al arrancar, usa una clave JWT temporal si no se define `Jwt:Key` y publica Swagger en `/swagger`.

Para levantar la API, las analíticas, la base y el frontend con Docker Compose, y cargar datos de prueba, ver [SETUP_LOCAL.md](SETUP_LOCAL.md).

Una migración nueva se crea con:

```bash
dotnet ef migrations add <Nombre>
```

## Pruebas

Las pruebas levantan la API completa contra una base real indicada en `HONEY_TEST_DB`. Debe ser una rama de prueba de Neon o un PostgreSQL local, nunca la base de producción: las pruebas crean y eliminan usuarios.

```bash
HONEY_TEST_DB="<cadena de conexión de prueba>" dotnet test
```

Cubren el módulo Empresa (saldos, facturación, importación y aislamiento entre usuarios), el registro sin reCAPTCHA, el aislamiento de transacciones y mensajes, los límites de uso y la eliminación de la cuenta. En GitHub Actions corren en cada push a `main` contra un PostgreSQL 16 temporal.

## Seguridad

- JWT de 60 minutos con tokens de refresco rotativos; contraseñas con BCrypt.
- Límites de uso: 5 intentos cada 5 minutos por IP en autenticación y en contacto, y 100 solicitudes por minuto por usuario en el resto.
- Cada consulta se limita a los datos del usuario autenticado.
- Cabeceras de seguridad en todas las respuestas y CORS por lista de orígenes.
- Ningún secreto se guarda en el repositorio.
