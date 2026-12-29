using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("abonos_cuentas_por_cobrar")]
public class AbonoCuentaPorCobrar
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int AbonoID { get; set; }

    public int CuentaPorCobrarID { get; set; }

    public int? CajaTurnoID { get; set; }

    public DateTime Fecha { get; set; } = DateTime.Now;

    public int Monto { get; set; }

    [Required]
    [MaxLength(40)]
    public string MedioPago { get; set; } = "Efectivo";

    [Required]
    [MaxLength(50)]
    public string UsuarioOperador { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Observacion { get; set; } = string.Empty;

    [ForeignKey(nameof(CuentaPorCobrarID))]
    public CuentaPorCobrar? CuentaPorCobrar { get; set; }
}
