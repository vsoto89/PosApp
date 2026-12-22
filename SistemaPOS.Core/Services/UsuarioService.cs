using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Helpers;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Services;

public class ResultadoLogin
{
    public bool Exitoso { get; init; }
    public string Mensaje { get; init; } = string.Empty;
    public Usuario? Usuario { get; init; }
}
public static class VistasSistema
{
    public sealed record VistaDefinicion(string Clave, string Etiqueta, string Icono);

    public static readonly IReadOnlyList<VistaDefinicion> Todas =
    [
        new("CAJA", "Control de Caja", "🏠"),
        new("VENTAS", "Punto de Venta", "🛒"),
        new("LIBRO_VENTAS", "Libro Ventas LVE", "📊"),
        new("LIBRO_COMPRAS", "Libro de Compras", "📄"),
        new("FOLIOS", "Control de Folios", "📋"),
        new("COMPRAS", "Recepción Compras", "📥"),
        new("CLIENTES", "Clientes", "👥"),
        new("COBRAR", "Cuentas por Cobrar", "💲"),
        new("PEDIDOS", "Pedidos / Reservas", "📅"),
        new("PRODUCTOS", "Productos", "📦"),
        new("USUARIOS", "Usuarios", "👤"),
        new("REPORTES", "Reportes", "📈"),
        new("CONFIGURACION", "Configuración", "⚙️")
    ];

    public static HashSet<string> ClavesPorDefectoSegunRol(string? rol)
    {
        if (!string.IsNullOrWhiteSpace(rol) &&
            rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase))
        {
            return Todas.Select(v => v.Clave).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        return ["VENTAS"];
    }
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

    private static bool VerificarClave(string claveGuardada, string claveIngresada)
    {
        return claveGuardada == claveIngresada;
    }

    public List<Usuario> ObtenerUsuarios(string filtro = "", string rol = "Todos", string estado = "Todos")
    {
        var query = _db.Usuarios.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(rol) && !rol.Equals("Todos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(u => u.Rol == rol);
        }

        if (estado.Equals("Activos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(u => u.Estado);
        }
        else if (estado.Equals("Inactivos", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(u => !u.Estado);
        }

        var lista = query.OrderBy(u => u.NombreUsuario).ToList();

        if (!string.IsNullOrWhiteSpace(filtro))
        {
            lista = lista
                .Where(u => BuscadorHelper.CoincidePorInicioDePalabra(
                    filtro,
                    u.NombreUsuario,
                    u.NombreCompleto,
                    u.Rol))
                .ToList();
        }

        return lista;
    }

    public List<string> ObtenerRolesDisponibles()
    {
        var rolesDb = _db.Usuarios
            .AsNoTracking()
            .Where(u => !string.IsNullOrWhiteSpace(u.Rol))
            .Select(u => u.Rol.Trim())
            .Distinct()
            .ToList();

        var lista = new List<string> { "Administrador" };
        foreach (var r in rolesDb.OrderBy(x => x))
        {
            if (!lista.Any(existing => existing.Equals(r, StringComparison.OrdinalIgnoreCase)))
            {
                lista.Add(r);
            }
        }

        return lista;
    }

    public void GuardarUsuario(Usuario usuario, bool esNuevo, int? usuarioActualId = null)
    {
        usuario.NombreUsuario = usuario.NombreUsuario.Trim();
        usuario.NombreCompleto = usuario.NombreCompleto.Trim();
        usuario.Rol = string.IsNullOrWhiteSpace(usuario.Rol) ? "Vendedor" : usuario.Rol.Trim();

        if (esNuevo)
        {
            bool duplicado = _db.Usuarios.Any(u => u.NombreUsuario.ToLower() == usuario.NombreUsuario.ToLower());
            if (duplicado)
            {
                throw new InvalidOperationException($"Ya existe un usuario con el login '{usuario.NombreUsuario}'.");
            }

            usuario.Estado = true;
            _db.Usuarios.Add(usuario);
        }
        else
        {
            var existente = _db.Usuarios.Find(usuario.UsuarioID)
                ?? throw new InvalidOperationException("No se encontró el usuario a actualizar.");

            bool eraAdminActivo = existente.Estado &&
                                existente.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase);

            if (eraAdminActivo)
            {
                bool sigueAdminActivo = usuario.Estado &&
                                        usuario.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase);

                if (!sigueAdminActivo)
                {
                    int adminsActivos = _db.Usuarios.Count(x =>
                        x.Estado && x.Rol.ToLower() == "administrador");

                    if (adminsActivos <= 1)
                    {
                        throw new InvalidOperationException(
                            "No puedes desactivar ni cambiar el rol del último Administrador activo del sistema.");
                    }
                }
            }

            bool duplicado = _db.Usuarios.Any(u =>
                u.UsuarioID != usuario.UsuarioID &&
                u.NombreUsuario.ToLower() == usuario.NombreUsuario.ToLower());

            if (duplicado)
            {
                throw new InvalidOperationException($"Ya existe otro usuario con el login '{usuario.NombreUsuario}'.");
            }

            existente.NombreUsuario = usuario.NombreUsuario;
            existente.NombreCompleto = usuario.NombreCompleto;
            if (!string.IsNullOrWhiteSpace(usuario.Clave))
            {
                existente.Clave = usuario.Clave;
            }
            existente.Rol = usuario.Rol;
            existente.PermisosVistas = usuario.PermisosVistas;
            existente.HorasTurno = usuario.HorasTurno;
            existente.Estado = usuario.Estado;
        }

        _db.SaveChanges();
    }

    public void EliminarUsuario(int usuarioId, int? usuarioActualId = null)
    {
        if (usuarioActualId.HasValue && usuarioActualId.Value == usuarioId)
        {
            throw new InvalidOperationException("No puedes eliminar el usuario con el que tienes sesión iniciada.");
        }

        var u = _db.Usuarios.Find(usuarioId)
            ?? throw new InvalidOperationException("El usuario seleccionado no existe.");

        if (u.Estado && u.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase))
        {
            int adminsActivos = _db.Usuarios.Count(x => x.Estado && x.Rol.ToLower() == "administrador");
            if (adminsActivos <= 1)
            {
                throw new InvalidOperationException("Debe quedar al menos un Administrador activo en el sistema.");
            }
        }

        try
        {
            _db.Usuarios.Remove(u);
            _db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException(
                "Este usuario tiene registros históricos asociados en el sistema. Desactívalo en su lugar para mantener la auditoría.");
        }
    }

    public static HashSet<string> ObtenerVistasPermitidas(Usuario? usuario)
    {
        if (usuario is null)
        {
            return [];
        }

        if (usuario.Rol.Equals("Administrador", StringComparison.OrdinalIgnoreCase))
        {
            return VistasSistema.Todas.Select(v => v.Clave).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(usuario.PermisosVistas))
        {
            try
            {
                var lista = JsonSerializer.Deserialize<List<string>>(usuario.PermisosVistas);
                if (lista is not null)
                {
                    return lista
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim().ToUpperInvariant())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                }
            }
            catch
            {
                // Si el JSON no es válido, cae a respaldo por rol
            }
        }

        return VistasSistema.ClavesPorDefectoSegunRol(usuario.Rol);
    }

    public static string SerializarVistas(IEnumerable<string> clavesVistas)
    {
        var limpias = clavesVistas
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        return JsonSerializer.Serialize(limpias);
    }
}