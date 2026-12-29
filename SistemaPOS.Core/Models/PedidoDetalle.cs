using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("pedido_detalles")]
public class PedidoDetalle
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int PedidoDetalleID { get; set; }

    public int PedidoID { get; set; }

    public int ProductoID { get; set; }

    [Required]
    [MaxLength(150)]
    public string NombreProducto { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public decimal PrecioUnitario { get; set; }

    public int SubTotal { get; set; }

    [Required]
    [MaxLength(20)]
    public string Unidad { get; set; } = "UN";

    [ForeignKey(nameof(PedidoID))]
    public Pedido? Pedido { get; set; }
}
