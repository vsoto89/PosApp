using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("pedidos")]
public class Pedido
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int PedidoID { get; set; }

    public int NroPedido { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.Now;

    public DateTime FechaEntrega { get; set; } = DateTime.Today.AddDays(1);

    public int? ClienteID { get; set; }

    [Required]
    [MaxLength(150)]
    public string ClienteNombre { get; set; } = "Consumidor Final";

    [MaxLength(20)]
    public string ClienteRut { get; set; } = string.Empty;

    [MaxLength(250)]
    public string DireccionDespacho { get; set; } = string.Empty;

    [MaxLength(30)]
    public string TelefonoContacto { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Vendedor { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string UsuarioOperador { get; set; } = string.Empty;

    public int Total { get; set; }

    public int Abono { get; set; }

    public int SaldoPendiente { get; set; }

    public bool RequiereDespacho { get; set; }

    /// <summary>
    /// Pendiente | EnPreparacion | Listo | Despachado | Facturado | Cancelado
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Estado { get; set; } = "Pendiente";

    public int? VentaID { get; set; }

    [MaxLength(250)]
    public string Observacion { get; set; } = string.Empty;

    [InverseProperty(nameof(PedidoDetalle.Pedido))]
    public List<PedidoDetalle> Detalles { get; set; } = [];
}
