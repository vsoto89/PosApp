using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("venta_detalles")]
public class VentaDetalle
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int VentaDetalleID { get; set; }

    public int VentaID { get; set; }

    public int ProductoID { get; set; }

    [Required]
    [MaxLength(150)]
    public string NombreProducto { get; set; } = string.Empty;

    /// <summary>
    /// Unidades enteras o gramos si Unidad == "gr".
    /// </summary>
    public int Cantidad { get; set; }

    [Column(TypeName = "decimal(12,4)")]
    public decimal PrecioUnitario { get; set; }

    public int SubTotal { get; set; }

    [Required]
    [MaxLength(10)]
    public string Unidad { get; set; } = "UN";

    [ForeignKey(nameof(VentaID))]
    public Venta? Venta { get; set; }
}
