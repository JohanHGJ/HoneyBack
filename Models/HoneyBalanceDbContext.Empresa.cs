using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Models;

public partial class HoneyBalanceDbContext
{
    public virtual DbSet<EmpresaConfiguracion> EmpresaConfiguraciones { get; set; }

    public virtual DbSet<EmpresaCuenta> EmpresaCuentas { get; set; }

    public virtual DbSet<EmpresaIngreso> EmpresaIngresos { get; set; }

    public virtual DbSet<EmpresaGasto> EmpresaGastos { get; set; }

    public virtual DbSet<EmpresaFactura> EmpresaFacturas { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        const string fechaHora = "timestamp without time zone";
        const string dinero = "decimal(15, 2)";

        modelBuilder.Entity<EmpresaConfiguracion>(entity =>
        {
            entity.HasKey(e => e.UsuarioId).HasName("PK_EmpresaConfiguraciones");
            entity.ToTable("EmpresaConfiguraciones");

            entity.Property(e => e.UsuarioId).HasColumnName("UsuarioID").ValueGeneratedNever();
            entity.Property(e => e.Nombre).HasMaxLength(150);
            entity.Property(e => e.Tipo).HasMaxLength(50);
            entity.Property(e => e.IdentificacionFiscal).HasMaxLength(30);
            entity.Property(e => e.Pais).HasMaxLength(60);
            entity.Property(e => e.Ciudad).HasMaxLength(80);
            entity.Property(e => e.Telefono).HasMaxLength(30);
            entity.Property(e => e.SitioWeb).HasMaxLength(200);
            entity.Property(e => e.Correo).HasMaxLength(150);
            entity.Property(e => e.Descripcion).HasMaxLength(500);
            entity.Property(e => e.Moneda).HasMaxLength(3);
            entity.Property(e => e.Locale).HasMaxLength(10);
            entity.Property(e => e.FechaActualizacion).HasDefaultValueSql("now()").HasColumnType(fechaHora);

            entity.HasOne(d => d.Usuario).WithOne()
                .HasForeignKey<EmpresaConfiguracion>(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmpresaConfiguraciones_Usuarios");
        });

        modelBuilder.Entity<EmpresaCuenta>(entity =>
        {
            entity.HasKey(e => e.CuentaId).HasName("PK_EmpresaCuentas");
            entity.ToTable("EmpresaCuentas");
            entity.HasIndex(e => e.UsuarioId, "IDX_EmpresaCuentas_Usuario");

            entity.Property(e => e.CuentaId).HasColumnName("CuentaID");
            entity.Property(e => e.UsuarioId).HasColumnName("UsuarioID");
            entity.Property(e => e.Nombre).HasMaxLength(100);
            entity.Property(e => e.Banco).HasMaxLength(100);
            entity.Property(e => e.Saldo).HasColumnType(dinero);
            entity.Property(e => e.Tipo).HasMaxLength(20);
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("now()").HasColumnType(fechaHora);

            entity.HasOne(d => d.Usuario).WithMany()
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmpresaCuentas_Usuarios");
        });

        modelBuilder.Entity<EmpresaIngreso>(entity =>
        {
            entity.HasKey(e => e.IngresoId).HasName("PK_EmpresaIngresos");
            entity.ToTable("EmpresaIngresos");
            entity.HasIndex(e => new { e.UsuarioId, e.Fecha }, "IDX_EmpresaIngresos_Usuario_Fecha");

            entity.Property(e => e.IngresoId).HasColumnName("IngresoID");
            entity.Property(e => e.UsuarioId).HasColumnName("UsuarioID");
            entity.Property(e => e.CuentaId).HasColumnName("CuentaID");
            entity.Property(e => e.Cliente).HasMaxLength(150);
            entity.Property(e => e.Concepto).HasMaxLength(300);
            entity.Property(e => e.Monto).HasColumnType(dinero);
            entity.Property(e => e.Estado).HasMaxLength(20);
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("now()").HasColumnType(fechaHora);

            entity.HasOne(d => d.Usuario).WithMany()
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmpresaIngresos_Usuarios");
            entity.HasOne(d => d.Cuenta).WithMany()
                .HasForeignKey(d => d.CuentaId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_EmpresaIngresos_EmpresaCuentas");
        });

        modelBuilder.Entity<EmpresaGasto>(entity =>
        {
            entity.HasKey(e => e.GastoId).HasName("PK_EmpresaGastos");
            entity.ToTable("EmpresaGastos");
            entity.HasIndex(e => new { e.UsuarioId, e.Fecha }, "IDX_EmpresaGastos_Usuario_Fecha");

            entity.Property(e => e.GastoId).HasColumnName("GastoID");
            entity.Property(e => e.UsuarioId).HasColumnName("UsuarioID");
            entity.Property(e => e.CuentaId).HasColumnName("CuentaID");
            entity.Property(e => e.Proveedor).HasMaxLength(150);
            entity.Property(e => e.Concepto).HasMaxLength(300);
            entity.Property(e => e.Monto).HasColumnType(dinero);
            entity.Property(e => e.Categoria).HasMaxLength(30);
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("now()").HasColumnType(fechaHora);

            entity.HasOne(d => d.Usuario).WithMany()
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmpresaGastos_Usuarios");
            entity.HasOne(d => d.Cuenta).WithMany()
                .HasForeignKey(d => d.CuentaId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_EmpresaGastos_EmpresaCuentas");
        });

        modelBuilder.Entity<EmpresaFactura>(entity =>
        {
            entity.HasKey(e => e.FacturaId).HasName("PK_EmpresaFacturas");
            entity.ToTable("EmpresaFacturas");
            entity.HasIndex(e => new { e.UsuarioId, e.Consecutivo }, "UQ_EmpresaFacturas_Usuario_Consecutivo").IsUnique();

            entity.Property(e => e.FacturaId).HasColumnName("FacturaID");
            entity.Property(e => e.UsuarioId).HasColumnName("UsuarioID");
            entity.Property(e => e.IngresoId).HasColumnName("IngresoID");
            entity.Property(e => e.Cliente).HasMaxLength(150);
            entity.Property(e => e.Concepto).HasMaxLength(300);
            entity.Property(e => e.Monto).HasColumnType(dinero);
            entity.Property(e => e.Estado).HasMaxLength(20);
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("now()").HasColumnType(fechaHora);

            entity.HasOne(d => d.Usuario).WithMany()
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmpresaFacturas_Usuarios");
            entity.HasOne(d => d.Ingreso).WithMany()
                .HasForeignKey(d => d.IngresoId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_EmpresaFacturas_EmpresaIngresos");
        });
    }
}
