using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public class ResultadoLogin
{
    public bool Exitoso { get; init; }
    public string Mensaje { get; init; } = string.Empty;
    public Usuario? Usuario { get; init; }
}

public class UsuarioService
{
    private readonly AppDbContext _db;

    public UsuarioService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ResultadoLogin> AutenticarAsync(string nombreUsuario, string clave)
    {
        string usuarioLimpio = nombreUsuario.Trim();

        if (string.IsNullOrWhiteSpace(usuarioLimpio) || string.IsNullOrEmpty(clave))
        {
            return new ResultadoLogin
            {
                Exitoso = false,
                Mensaje = "Debes ingresar usuario y contraseña."
            };
        }

        // Busca el usuario activo sin rastrear cambios en memoria
        var usuario = await _db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NombreUsuario.ToLower() == usuarioLimpio.ToLower());

        if (usuario == null)
        {
            return new ResultadoLogin
            {
                Exitoso = false,
                Mensaje = "Usuario no encontrado."
            };
        }

        if (!usuario.Estado)
        {
            return new ResultadoLogin
            {
                Exitoso = false,
                Mensaje = "El usuario está inactivo. Contacta a un administrador."
            };
        }

        if (!VerificarClave(usuario.Clave, clave))
        {
            return new ResultadoLogin
            {
                Exitoso = false,
                Mensaje = "Contraseña incorrecta."
            };
        }

        return new ResultadoLogin
        {
            Exitoso = true,
            Mensaje = $"Bienvenido, {usuario.NombreCompleto}.",
            Usuario = usuario
        };
    }

    // Punto único para validar la clave; más adelante puede evolucionar a hash sin cambiar la llamada
    private static bool VerificarClave(string claveGuardada, string claveIngresada)
    {
        return claveGuardada == claveIngresada;
    }
}