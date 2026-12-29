using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("cuentas_por_cobrar")]
public class CuentaPorCobrar
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int CuentaPorCobrarID { get; set; }

    public int ClienteID { get; set; }

    public int VentaID { get; set; }

    public DateTime FechaEmision { get; set; } = DateTime.Now;

    public DateTime? FechaVencimiento { get; set; }

    public int MontoOriginal { get; set; }

    public int MontoPagado { get; set; }

    public int SaldoPendiente { get; set; }

    /// <summary>
    /// Pendiente | Parcial | Pagada | Anulada
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Estado { get; set; } = "Pendiente";

    [MaxLength(250)]
    public string Observacion { get; set; } = string.Empty;

    [InverseProperty(nameof(AbonoCuentaPorCobrar.CuentaPorCobrar))]
    public List<AbonoCuentaPorCobrar> Abonos { get; set; } = [];
}
