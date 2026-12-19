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

    [Required]
    [MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Categoria { get; set; } = "General";

    [MaxLength(100)]
    public string Familia { get; set; } = "General";

    public bool EsPesable { get; set; } = false;

    /// <summary>
    /// Costo neto del producto (sin IVA).
    /// En productos pesables corresponde al costo por gramo (o unidad base).
    /// </summary>
    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioCosto { get; set; } = 0m;

    /// <summary>
    /// Precio de venta final con IVA incluido (Lista 1).
    /// En productos pesables corresponde al precio por gramo (ej: $9.520/Kg -> 9.52m por gramo).
    /// </summary>
    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioVenta { get; set; } = 0m;

    /// <summary>
    /// Stock actual: unidades enteras o gramos si EsPesable es true.
    /// </summary>
    public int Stock { get; set; } = 0;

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
}