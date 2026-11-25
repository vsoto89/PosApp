using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models
{
    [Table("caja_turnos")]
    public class CajaTurno
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int CajaTurnoID { get; set; }

        [Required]
        [MaxLength(50)]
        public string Usuario { get; set; } = "admin";

        public DateTime FechaApertura { get; set; } = DateTime.Now;

        public DateTime? FechaCierre { get; set; }

        public DateTime? FechaLimite { get; set; }

        public int HorasExtendidas { get; set; } = 0;

        public int MontoInicial { get; set; }

        public int MontoEfectivoVentas { get; set; }

        public int MontoTarjetaVentas { get; set; }

        public int MontoTransferenciaVentas { get; set; }

        public int MontoCreditoComercial { get; set; }

        public int? MontoEfectivoReal { get; set; }

        public int? Diferencia { get; set; }

        [Required]
        [MaxLength(20)]
        public string Estado { get; set; } = "Abierta"; // Abierta / Cerrada

        public string? Observaciones { get; set; }
    }
}