using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SistemaPOS.Core.Models;

[Table("configuracion_pos")]
public class ConfiguracionPos
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ConfiguracionID { get; set; }

    // Orden personalizado en Punto de Venta (JSON arrays)
    public string OrdenProductosJson { get; set; } = "[]";
    public string OrdenProductosPorCategoriaJson { get; set; } = "{}";
    public string OrdenCategoriasJson { get; set; } = "[]";
    public string OrdenFamiliasJson { get; set; } = "[]";
    public string ColoresCategoriasJson { get; set; } = "{}";
    [MaxLength(20)]
    public string ModoOrdenPos { get; set; } = "Personalizado";
    public bool MostrarGeneralYTodasPos { get; set; } = false;

    // Datos de Empresa y Boleta / Ticket
    [MaxLength(120)]
    public string NombreFantasia { get; set; } = "Mi Local Comercial";

    [MaxLength(150)]
    public string RazonSocial { get; set; } = string.Empty;

    [MaxLength(20)]
    public string RutEmpresa { get; set; } = string.Empty;

    [MaxLength(150)]
    public string Giro { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Direccion { get; set; } = string.Empty;

    [MaxLength(100)]
    public string ComunaCiudad { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Telefono { get; set; } = string.Empty;

    [MaxLength(100)]
    public string EmailContacto { get; set; } = string.Empty;

    [MaxLength(250)]
    public string MensajePieTicket { get; set; } = "¡Gracias por su compra!";

    public int AnchoTicketMm { get; set; } = 80;
    public bool ImprimirAutomatico { get; set; } = false;
    public bool MostrarRutEnTicket { get; set; } = true;

    // Parámetros Operativos
    public int PorcentajeIva { get; set; } = 19;
    public int StockBajoUnidades { get; set; } = 5;
    public int StockBajoGramos { get; set; } = 1000;
    public int HorasTurnoPorDefecto { get; set; } = 8;
    public bool PermitirVenderSinStock { get; set; } = false;

    // Listas de Precios (1..10)
    public int CantidadListasPrecios { get; set; } = 3;
    public string NombresListasPreciosJson { get; set; } = "[\"Público\",\"Cliente Frecuente\",\"Mayorista\",\"Lista 4\",\"Lista 5\",\"Lista 6\",\"Lista 7\",\"Lista 8\",\"Lista 9\",\"Lista 10\"]";

    // Tarifas de Despacho por Comuna (JSON array)
    public string TarifasDespachoJson { get; set; } = "[]";
}
