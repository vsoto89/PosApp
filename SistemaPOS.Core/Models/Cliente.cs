using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("clientes")]
public class Cliente
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ClienteID { get; set; }

    [Required]
    [MaxLength(20)]
    public string Rut { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(150)]
    public string Giro { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Direccion { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Comuna { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Telefono { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    public bool TieneCredito { get; set; } = false;

    public int LimiteCredito { get; set; } = 0;

    public int DiasPlazo { get; set; } = 30;

    /// <summary>
    /// Lista de precio asignada al cliente (1 = Público, 2..10 = Listas de beneficio).
    /// </summary>
    public int ListaPrecioAsignada { get; set; } = 1;

    public bool Activo { get; set; } = true;

    public DateTime FechaRegistro { get; set; } = DateTime.Now;
}
