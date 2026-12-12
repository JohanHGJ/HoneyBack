using System;
using System.Collections.Generic;

namespace HoneyBack.Models;

public partial class Usuario
{
    public int UsuarioId { get; set; }

    public string NombreCompleto { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public DateTime FechaRegistro { get; set; }

    public string? Telefono { get; set; }

    public DateTime? FechaUltimaActualizacion { get; set; }

    public bool? Activo { get; set; }

    public string? PreferenciasMoneda { get; set; }

    public string? AvatarUrl { get; set; }

    public RolUsuario Rol { get; set; } = RolUsuario.Usuario;

    public virtual ConfiguracionesUsuario? ConfiguracionesUsuario { get; set; }

    public virtual ICollection<MensajesContacto> MensajesContactos { get; set; } = new List<MensajesContacto>();

    public virtual ICollection<MetasAhorro> MetasAhorros { get; set; } = new List<MetasAhorro>();

    public virtual ICollection<Sesion> Sesiones { get; set; } = new List<Sesion>();

    public virtual ICollection<Transaccion> Transacciones { get; set; } = new List<Transaccion>();

    public virtual ICollection<EntornoPersonal> EntornosPersonales { get; set; } = new List<EntornoPersonal>();
}
