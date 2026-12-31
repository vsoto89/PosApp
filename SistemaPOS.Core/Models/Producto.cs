using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("productos")]
public class Producto
{
    private const decimal FactorIva = 1.19m;

    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ProductoID { get; set; }

    [Required]
    [MaxLength(50)]
    public string CodigoBarra { get; set; } = string.Empty;

    [MaxLength(50)]
    public string CodigoInterno { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(80)]
    public string NombreCorto { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Marca { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Categoria { get; set; } = "General";

    /// <summary>
    /// Categorías adicionales en JSON (ej: ["Bebidas", "Cervezas"]) para mostrar el producto en más de una categoría en POS.
    /// </summary>
    public string CategoriasExtraJson { get; set; } = "[]";

    [MaxLength(100)]
    public string Familia { get; set; } = "General";

    /// <summary>
    /// Familia específica por categoría secundaria en JSON (ej: {"Snacks": "Papas"}).
    /// </summary>
    public string FamiliasPorCategoriaJson { get; set; } = "{}";

    public bool EsPesable { get; set; } = false;

    /// <summary>
    /// Costo neto del producto (sin IVA).
    /// En productos pesables corresponde al costo por gramo (o unidad base).
    /// </summary>
    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioCosto { get; set; } = 0m;

    /// <summary>
    /// Precio de venta final con IVA incluido (Lista 1 / Público).
    /// En productos pesables corresponde al precio por gramo (ej: $9.520/Kg -> 9.52m por gramo).
    /// </summary>
    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioVenta { get; set; } = 0m;

    /// <summary>
    /// Precio promocional / liquidación con IVA incluido.
    /// </summary>
    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioOferta { get; set; } = 0m;

    public bool OfertaActiva { get; set; } = false;

    /// <summary>
    /// Listas de precios adicionales (2..10) y cantidades mínimas por volumen en JSON.
    /// </summary>
    public string ListasPreciosJson { get; set; } = "[]";

    /// <summary>
    /// Stock actual: unidades enteras o gramos si EsPesable es true.
    /// </summary>
    public int Stock { get; set; } = 0;

    /// <summary>
    /// Stock mínimo específico del producto (0 = usa el umbral global de ConfiguracionPos).
    /// </summary>
    public int StockMinimo { get; set; } = 0;

    public bool ControlarStock { get; set; } = true;

    public DateTime? FechaVencimiento { get; set; }

    public bool Estado { get; set; } = true;
    
    [MaxLength(260)]
    public string? ImagenArchivo { get; set; }

    // =========================================================================
    // PROPIEDADES CALCULADAS EN VIVO (NO SE GUARDAN COMO COLUMNA EN MYSQL)
    // =========================================================================

    [NotMapped]
    public decimal PrecioVentaNeto => PrecioVenta > 0m
        ? Math.Round(PrecioVenta / FactorIva, 4)
        : 0m;

    /// <summary>
    /// Diferencia neta entre lo que se vende (sin IVA) y lo que costó (neto).
    /// </summary>
    [NotMapped]
    public decimal GananciaNeta => PrecioVentaNeto - PrecioCosto;

    /// <summary>
    /// Porcentaje de ganancia sobre el costo neto: ((VentaNeta - CostoNeto) / CostoNeto) * 100.
    /// </summary>
    [NotMapped]
    public decimal PorcentajeMargen => PrecioCosto > 0m
        ? Math.Round(((PrecioVentaNeto - PrecioCosto) / PrecioCosto) * 100m, 1)
        : 0m;

    public List<string> ObtenerCategoriasTodas()
    {
        var lista = new List<string>();
        if (!string.IsNullOrWhiteSpace(Categoria))
            lista.Add(Categoria.Trim());

        if (!string.IsNullOrWhiteSpace(CategoriasExtraJson))
        {
            try
            {
                var extras = System.Text.Json.JsonSerializer.Deserialize<List<string>>(CategoriasExtraJson);
                if (extras is not null)
                {
                    foreach (var ex in extras)
                    {
                        string limpia = (ex ?? string.Empty).Trim();
                        if (!string.IsNullOrWhiteSpace(limpia) &&
                            !lista.Contains(limpia, StringComparer.OrdinalIgnoreCase))
                        {
                            lista.Add(limpia);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        return lista;
    }

    public List<string> ObtenerFamiliasTodas()
    {
        var lista = new List<string>();
        if (!string.IsNullOrWhiteSpace(Familia))
            lista.Add(Familia.Trim());

        if (!string.IsNullOrWhiteSpace(FamiliasPorCategoriaJson))
        {
            try
            {
                var mapa = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(FamiliasPorCategoriaJson);
                if (mapa is not null)
                {
                    foreach (var fam in mapa.Values)
                    {
                        string limpia = (fam ?? string.Empty).Trim();
                        if (!string.IsNullOrWhiteSpace(limpia) &&
                            !lista.Contains(limpia, StringComparer.OrdinalIgnoreCase))
                        {
                            lista.Add(limpia);
                        }
                    }
                }
            }
            catch { }
        }

        return lista;
    }

    public bool PerteneceACategoria(string? categoria)
    {
        if (string.IsNullOrWhiteSpace(categoria))
            return true;

        string target = categoria.Trim();
        return ObtenerCategoriasTodas().Any(c => string.Equals(c, target, StringComparison.OrdinalIgnoreCase));
    }

    public string ObtenerFamiliaEnCategoria(string? categoria)
    {
        if (!string.IsNullOrWhiteSpace(categoria) &&
            !string.Equals(Categoria?.Trim(), categoria.Trim(), StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(FamiliasPorCategoriaJson))
        {
            try
            {
                var mapa = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(FamiliasPorCategoriaJson);
                if (mapa is not null)
                {
                    var match = mapa.FirstOrDefault(kv => string.Equals(kv.Key, categoria.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrWhiteSpace(match.Value))
                        return match.Value.Trim();
                }
            }
            catch { }
        }

        return Familia;
    }

    public void AsignarFamiliaEnCategoria(string categoria, string familia)
    {
        string catLimpia = categoria.Trim();
        string famLimpia = string.IsNullOrWhiteSpace(familia) ? "General" : familia.Trim();

        if (string.Equals(Categoria?.Trim(), catLimpia, StringComparison.OrdinalIgnoreCase))
        {
            Familia = famLimpia;
            return;
        }

        var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(FamiliasPorCategoriaJson))
        {
            try
            {
                var existente = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(FamiliasPorCategoriaJson);
                if (existente is not null)
                {
                    foreach (var kv in existente)
                        mapa[kv.Key] = kv.Value;
                }
            }
            catch { }
        }

        mapa[catLimpia] = famLimpia;
        FamiliasPorCategoriaJson = System.Text.Json.JsonSerializer.Serialize(mapa);
    }

    public void AgregarACategoria(string categoria, string? familiaExplicita = null)
    {
        string catLimpia = categoria.Trim();
        if (string.IsNullOrWhiteSpace(catLimpia))
            return;

        if (string.IsNullOrWhiteSpace(Categoria) ||
            string.Equals(Categoria, "General", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Categoria, "Sin asignar", StringComparison.OrdinalIgnoreCase))
        {
            Categoria = catLimpia;
            if (!string.IsNullOrWhiteSpace(familiaExplicita))
                Familia = familiaExplicita.Trim();
            else if (string.IsNullOrWhiteSpace(Familia) || string.Equals(Familia, "Sin asignar", StringComparison.OrdinalIgnoreCase))
                Familia = "General";
            return;
        }

        if (!PerteneceACategoria(catLimpia))
        {
            var extras = ObtenerCategoriasTodas().Skip(1).ToList();
            extras.Add(catLimpia);
            CategoriasExtraJson = System.Text.Json.JsonSerializer.Serialize(extras);
        }

        if (!string.IsNullOrWhiteSpace(familiaExplicita))
            AsignarFamiliaEnCategoria(catLimpia, familiaExplicita);
    }

    public void QuitarDeCategoria(string categoria)
    {
        string target = categoria.Trim();
        var todas = ObtenerCategoriasTodas()
            .Where(c => !string.Equals(c, target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(FamiliasPorCategoriaJson))
        {
            try
            {
                var parsed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(FamiliasPorCategoriaJson);
                if (parsed is not null)
                {
                    foreach (var kv in parsed)
                    {
                        if (!string.Equals(kv.Key, target, StringComparison.OrdinalIgnoreCase))
                            mapa[kv.Key] = kv.Value;
                    }
                }
            }
            catch { }
        }

        if (todas.Count == 0)
        {
            Categoria = "Sin asignar";
            CategoriasExtraJson = "[]";
            Familia = "Sin asignar";
            FamiliasPorCategoriaJson = "{}";
            return;
        }

        string nuevaPrincipal = todas[0];
        if (!string.Equals(Categoria, nuevaPrincipal, StringComparison.OrdinalIgnoreCase) &&
            mapa.TryGetValue(nuevaPrincipal, out var famPromovida) &&
            !string.IsNullOrWhiteSpace(famPromovida))
        {
            Familia = famPromovida;
            mapa.Remove(nuevaPrincipal);
        }

        Categoria = nuevaPrincipal;
        CategoriasExtraJson = System.Text.Json.JsonSerializer.Serialize(todas.Skip(1).ToList());
        FamiliasPorCategoriaJson = System.Text.Json.JsonSerializer.Serialize(mapa);
    }
}