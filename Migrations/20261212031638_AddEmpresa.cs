using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoneyBack.Migrations
{
    /// <inheritdoc />
    public partial class AddEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmpresaConfiguraciones",
                columns: table => new
                {
                    UsuarioID = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IdentificacionFiscal = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Pais = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Ciudad = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SitioWeb = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Correo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Locale = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    MostrarCentavos = table.Column<bool>(type: "boolean", nullable: false),
                    MostrarSimbolo = table.Column<bool>(type: "boolean", nullable: false),
                    FechaActualizacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaConfiguraciones", x => x.UsuarioID);
                    table.ForeignKey(
                        name: "FK_EmpresaConfiguraciones_Usuarios",
                        column: x => x.UsuarioID,
                        principalTable: "Usuarios",
                        principalColumn: "UsuarioID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaCuentas",
                columns: table => new
                {
                    CuentaID = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioID = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Banco = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Saldo = table.Column<decimal>(type: "numeric(15,2)", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaCuentas", x => x.CuentaID);
                    table.ForeignKey(
                        name: "FK_EmpresaCuentas_Usuarios",
                        column: x => x.UsuarioID,
                        principalTable: "Usuarios",
                        principalColumn: "UsuarioID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaGastos",
                columns: table => new
                {
                    GastoID = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioID = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Proveedor = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Concepto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(15,2)", nullable: false),
                    Categoria = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CuentaID = table.Column<Guid>(type: "uuid", nullable: true),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaGastos", x => x.GastoID);
                    table.ForeignKey(
                        name: "FK_EmpresaGastos_EmpresaCuentas",
                        column: x => x.CuentaID,
                        principalTable: "EmpresaCuentas",
                        principalColumn: "CuentaID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EmpresaGastos_Usuarios",
                        column: x => x.UsuarioID,
                        principalTable: "Usuarios",
                        principalColumn: "UsuarioID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaIngresos",
                columns: table => new
                {
                    IngresoID = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioID = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Cliente = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Concepto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(15,2)", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CuentaID = table.Column<Guid>(type: "uuid", nullable: true),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaIngresos", x => x.IngresoID);
                    table.ForeignKey(
                        name: "FK_EmpresaIngresos_EmpresaCuentas",
                        column: x => x.CuentaID,
                        principalTable: "EmpresaCuentas",
                        principalColumn: "CuentaID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EmpresaIngresos_Usuarios",
                        column: x => x.UsuarioID,
                        principalTable: "Usuarios",
                        principalColumn: "UsuarioID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmpresaFacturas",
                columns: table => new
                {
                    FacturaID = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioID = table.Column<int>(type: "integer", nullable: false),
                    Consecutivo = table.Column<int>(type: "integer", nullable: false),
                    Cliente = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Concepto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(15,2)", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Vencimiento = table.Column<DateOnly>(type: "date", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IngresoID = table.Column<Guid>(type: "uuid", nullable: true),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmpresaFacturas", x => x.FacturaID);
                    table.ForeignKey(
                        name: "FK_EmpresaFacturas_EmpresaIngresos",
                        column: x => x.IngresoID,
                        principalTable: "EmpresaIngresos",
                        principalColumn: "IngresoID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EmpresaFacturas_Usuarios",
                        column: x => x.UsuarioID,
                        principalTable: "Usuarios",
                        principalColumn: "UsuarioID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IDX_EmpresaCuentas_Usuario",
                table: "EmpresaCuentas",
                column: "UsuarioID");

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaFacturas_IngresoID",
                table: "EmpresaFacturas",
                column: "IngresoID");

            migrationBuilder.CreateIndex(
                name: "UQ_EmpresaFacturas_Usuario_Consecutivo",
                table: "EmpresaFacturas",
                columns: new[] { "UsuarioID", "Consecutivo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IDX_EmpresaGastos_Usuario_Fecha",
                table: "EmpresaGastos",
                columns: new[] { "UsuarioID", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaGastos_CuentaID",
                table: "EmpresaGastos",
                column: "CuentaID");

            migrationBuilder.CreateIndex(
                name: "IDX_EmpresaIngresos_Usuario_Fecha",
                table: "EmpresaIngresos",
                columns: new[] { "UsuarioID", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_EmpresaIngresos_CuentaID",
                table: "EmpresaIngresos",
                column: "CuentaID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmpresaConfiguraciones");

            migrationBuilder.DropTable(
                name: "EmpresaFacturas");

            migrationBuilder.DropTable(
                name: "EmpresaGastos");

            migrationBuilder.DropTable(
                name: "EmpresaIngresos");

            migrationBuilder.DropTable(
                name: "EmpresaCuentas");
        }
    }
}
