using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("folios")]
public class Folio
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int FolioID { get; set; }

    /// <summary>
    /// 39 = Boleta Electrónica, 33 = Factura Electrónica, 61 = Nota de Crédito Electrónica,
    /// 56 = Nota de Débito Electrónica, 52 = Guía de Despacho Electrónica.
    /// </summary>
    public int TipoDocumento { get; set; } = 39;

    [Required]
    [MaxLength(60)]
    public string Documento { get; set; } = "Boleta Electrónica";

    public int Desde { get; set; }

    public int Hasta { get; set; }

    /// <summary>
    /// Último folio utilizado dentro del rango. 0 indica que aún no se consume ninguno.
    /// </summary>
    public int UltimoUsado { get; set; }

    public DateTime FechaAutorizacion { get; set; } = DateTime.Today;

    public bool Activo { get; set; } = true;

    [MaxLength(200)]
    public string? Observacion { get; set; }

    [NotMapped]
    public int TotalRango => Hasta >= Desde && Desde > 0 ? (Hasta - Desde + 1) : 0;

    [NotMapped]
    public int Consumidos
    {
        get
        {
            if (TotalRango == 0 || UltimoUsado < Desde)
                return 0;

            return Math.Min(TotalRango, UltimoUsado - Desde + 1);
        }
    }

    [NotMapped]
    public int Disponibles => Math.Max(0, TotalRango - Consumidos);

    [NotMapped]
    public int ProximoFolio => Disponibles > 0
        ? (UltimoUsado < Desde ? Desde : UltimoUsado + 1)
        : 0;

    [NotMapped]
    public bool EstaAgotado => TotalRango > 0 && Disponibles == 0;
}
