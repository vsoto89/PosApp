using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("compra_detalles")]
public class CompraDetalle
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int CompraDetalleID { get; set; }

    public int CompraID { get; set; }

    public int? ProductoID { get; set; }

    [Required]
    [MaxLength(150)]
    public string Descripcion { get; set; } = string.Empty;

    /// <summary>
    /// Unidades enteras o gramos si Unidad == "gr".
    /// </summary>
    public int Cantidad { get; set; }

    [Column(TypeName = "decimal(12,4)")]
    public decimal CostoUnitarioNeto { get; set; }

    public int SubTotalNeto { get; set; }

    [Required]
    [MaxLength(10)]
    public string Unidad { get; set; } = "UN";

    [ForeignKey(nameof(CompraID))]
    public Compra? Compra { get; set; }
}
