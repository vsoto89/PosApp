using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("ventas")]
public class Venta
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int VentaID { get; set; }

    public int? CajaTurnoID { get; set; }

    public int NroTicket { get; set; }

    public DateTime FechaTicket { get; set; } = DateTime.Now;

    /// <summary>
    /// 0 = Ticket de Atención, 39 = Boleta Electrónica, 33 = Factura Electrónica.
    /// </summary>
    public int TipoDocumento { get; set; } = 0;

    [Required]
    [MaxLength(60)]
    public string Documento { get; set; } = "Ticket de Atención";

    public int NroDTE { get; set; }

    public DateTime FecDoc { get; set; } = DateTime.Now;

    public int SubTotal { get; set; }

    public int Descuento { get; set; }

    public int Neto { get; set; }

    public int Iva { get; set; }

    public int Total { get; set; }

    [Required]
    [MaxLength(50)]
    public string UsuarioOperador { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Vendedor { get; set; } = string.Empty;

    public int? ClienteID { get; set; }

    [Required]
    [MaxLength(150)]
    public string ClienteNombre { get; set; } = "Consumidor Final";

    [MaxLength(20)]
    public string ClienteRut { get; set; } = string.Empty;

    /// <summary>
    /// Pendiente | EnEspera | Emitido | Anulado
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Estado { get; set; } = "Pendiente";

    [MaxLength(40)]
    public string MedioPago { get; set; } = "Efectivo";

    public int Vuelto { get; set; }

    public int? VentaReferenciaID { get; set; }

    public int? DocReferenciaTipo { get; set; }

    public int? DocReferenciaFolio { get; set; }

    /// <summary>
    /// Código de referencia SII para Nota de Crédito (61):
    /// 1 = Anula documento, 2 = Corrige texto, 3 = Corrige montos.
    /// </summary>
    public int? CodRef { get; set; }

    [MaxLength(250)]
    public string? RazonRef { get; set; }

    [InverseProperty(nameof(VentaDetalle.Venta))]
    public List<VentaDetalle> Detalles { get; set; } = [];
}
