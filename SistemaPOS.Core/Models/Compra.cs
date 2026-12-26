using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("compras")]
public class Compra
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int CompraID { get; set; }

    public DateTime Fecha { get; set; } = DateTime.Now;

    /// <summary>
    /// Mercaderia | Gasto
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string TipoCompra { get; set; } = "Mercaderia";

    [MaxLength(60)]
    public string? CategoriaGasto { get; set; }

    /// <summary>
    /// 33 = Factura Electrónica, 52 = Guía de Despacho, 39 = Boleta, 0 = Comprobante Interno.
    /// </summary>
    public int TipoDocumento { get; set; } = 33;

    [Required]
    [MaxLength(60)]
    public string Documento { get; set; } = "Factura Electrónica";

    public int FolioDocumento { get; set; }

    [MaxLength(20)]
    public string ProveedorRut { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string ProveedorNombre { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string FormaPago { get; set; } = "Contado";

    public int Neto { get; set; }

    public int Iva { get; set; }

    public int Total { get; set; }

    [MaxLength(250)]
    public string? Observacion { get; set; }

    [Required]
    [MaxLength(50)]
    public string UsuarioOperador { get; set; } = string.Empty;

    /// <summary>
    /// Recibida | Anulada
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Estado { get; set; } = "Recibida";

    [InverseProperty(nameof(CompraDetalle.Compra))]
    public List<CompraDetalle> Detalles { get; set; } = [];
}
