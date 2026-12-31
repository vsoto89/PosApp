using Microsoft.EntityFrameworkCore;
using SistemaPOS.Core.Models;

namespace SistemaPOS.Core.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<CajaTurno> CajaTurnos { get; set; } = null!;
        public DbSet<Usuario> Usuarios => Set<Usuario>();
        public DbSet<Producto> Productos => Set<Producto>();
        public DbSet<Venta> Ventas => Set<Venta>();
        public DbSet<VentaDetalle> VentaDetalles => Set<VentaDetalle>();
        public DbSet<Folio> Folios => Set<Folio>();
        public DbSet<Compra> Compras => Set<Compra>();
        public DbSet<CompraDetalle> CompraDetalles => Set<CompraDetalle>();
        public DbSet<ConfiguracionPos> ConfiguracionesPos => Set<ConfiguracionPos>();
        public DbSet<Cliente> Clientes => Set<Cliente>();
        public DbSet<CuentaPorCobrar> CuentasPorCobrar => Set<CuentaPorCobrar>();
        public DbSet<AbonoCuentaPorCobrar> AbonosCuentasPorCobrar => Set<AbonoCuentaPorCobrar>();
        public DbSet<Proveedor> Proveedores => Set<Proveedor>();
        public DbSet<Pedido> Pedidos => Set<Pedido>();
        public DbSet<PedidoDetalle> PedidoDetalles => Set<PedidoDetalle>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<CajaTurno>(entity =>
            {
                entity.HasIndex(e => e.Usuario)
                      .HasDatabaseName("idx_cajaturno_user");

                entity.HasIndex(e => e.Estado)
                      .HasDatabaseName("idx_cajaturno_estado");
            });

            modelBuilder.Entity<Usuario>(entity =>
            {
                entity.ToTable("usuarios");
                entity.HasKey(u => u.UsuarioID);
                entity.Property(u => u.NombreUsuario).HasMaxLength(50).IsRequired();
                entity.Property(u => u.Clave).HasMaxLength(100).IsRequired();
                entity.Property(u => u.NombreCompleto).HasMaxLength(100).IsRequired();
                entity.Property(u => u.Rol).HasMaxLength(50).IsRequired();
                entity.Property(u => u.PermisosVistas).HasMaxLength(500);
            });

            modelBuilder.Entity<Venta>(entity =>
            {
                entity.HasIndex(v => v.Estado)
                      .HasDatabaseName("idx_ventas_estado");

                entity.HasIndex(v => v.NroTicket)
                      .HasDatabaseName("idx_ventas_nroticket");

                entity.HasIndex(v => v.CajaTurnoID)
                      .HasDatabaseName("idx_ventas_cajaturno");
            });

            modelBuilder.Entity<VentaDetalle>(entity =>
            {
                entity.HasIndex(d => d.VentaID)
                      .HasDatabaseName("idx_ventadetalles_ventaid");
            });

            modelBuilder.Entity<Folio>(entity =>
            {
                entity.HasIndex(f => f.TipoDocumento)
                      .HasDatabaseName("idx_folios_tipodoc");
            });

            modelBuilder.Entity<Compra>(entity =>
            {
                entity.HasIndex(c => c.Fecha)
                      .HasDatabaseName("idx_compras_fecha");

                entity.HasIndex(c => c.TipoCompra)
                      .HasDatabaseName("idx_compras_tipo");
            });

            modelBuilder.Entity<CompraDetalle>(entity =>
            {
                entity.HasIndex(d => d.CompraID)
                      .HasDatabaseName("idx_compradetalles_compraid");
            });

            modelBuilder.Entity<Cliente>(entity =>
            {
                entity.HasIndex(c => c.Rut)
                      .HasDatabaseName("idx_clientes_rut");

                entity.HasIndex(c => c.Nombre)
                      .HasDatabaseName("idx_clientes_nombre");
            });

            modelBuilder.Entity<CuentaPorCobrar>(entity =>
            {
                entity.HasIndex(c => c.ClienteID)
                      .HasDatabaseName("idx_cxc_clienteid");

                entity.HasIndex(c => c.Estado)
                      .HasDatabaseName("idx_cxc_estado");

                entity.HasIndex(c => c.VentaID)
                      .HasDatabaseName("idx_cxc_ventaid");
            });

            modelBuilder.Entity<AbonoCuentaPorCobrar>(entity =>
            {
                entity.HasIndex(a => a.CuentaPorCobrarID)
                      .HasDatabaseName("idx_abonos_cxcid");
            });

            modelBuilder.Entity<Proveedor>(entity =>
            {
                entity.HasIndex(p => p.Rut)
                      .HasDatabaseName("idx_proveedores_rut");

                entity.HasIndex(p => p.Nombre)
                      .HasDatabaseName("idx_proveedores_nombre");
            });

            modelBuilder.Entity<Pedido>(entity =>
            {
                entity.HasIndex(p => p.Estado)
                      .HasDatabaseName("idx_pedidos_estado");

                entity.HasIndex(p => p.FechaEntrega)
                      .HasDatabaseName("idx_pedidos_fechaentrega");
            });

            modelBuilder.Entity<PedidoDetalle>(entity =>
            {
                entity.HasIndex(d => d.PedidoID)
                      .HasDatabaseName("idx_pedidodetalles_pedidoid");
            });
        }

        private static bool _esquemaPreciosVerificado;
        private static readonly SemaphoreSlim _esquemaLock = new(1, 1);

        public static async Task AsegurarEsquemaPreciosAsync(AppDbContext db)
        {
            if (_esquemaPreciosVerificado)
                return;

            await _esquemaLock.WaitAsync();
            try
            {
                if (_esquemaPreciosVerificado)
                    return;

                var columnas = new (string Tabla, string Columna, string Definicion)[]
                {
                    ("productos", "CodigoInterno", "VARCHAR(50) NOT NULL DEFAULT ''"),
                    ("productos", "NombreCorto", "VARCHAR(80) NOT NULL DEFAULT ''"),
                    ("productos", "Marca", "VARCHAR(100) NOT NULL DEFAULT ''"),
                    ("productos", "PrecioOferta", "DECIMAL(12,4) NOT NULL DEFAULT 0"),
                    ("productos", "OfertaActiva", "TINYINT(1) NOT NULL DEFAULT 0"),
                    ("productos", "ListasPreciosJson", "TEXT NOT NULL"),
                    ("productos", "CategoriasExtraJson", "TEXT NOT NULL"),
                    ("productos", "FamiliasPorCategoriaJson", "TEXT NOT NULL"),
                    ("productos", "StockMinimo", "INT NOT NULL DEFAULT 0"),
                    ("productos", "ControlarStock", "TINYINT(1) NOT NULL DEFAULT 1"),
                    ("productos", "FechaVencimiento", "DATETIME NULL"),
                    ("clientes", "ListaPrecioAsignada", "INT NOT NULL DEFAULT 1"),
                    ("configuracion_pos", "CantidadListasPrecios", "INT NOT NULL DEFAULT 3"),
                    ("configuracion_pos", "NombresListasPreciosJson", "TEXT NOT NULL"),
                    ("configuracion_pos", "ColoresCategoriasJson", "TEXT NOT NULL"),
                    ("configuracion_pos", "OrdenProductosPorCategoriaJson", "TEXT NOT NULL"),
                    ("configuracion_pos", "TarifasDespachoJson", "TEXT NOT NULL")
                };

                var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                    await conn.OpenAsync();

                foreach (var (tabla, col, def) in columnas)
                {
                    using var cmdCheck = conn.CreateCommand();
                    cmdCheck.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @c";
                    var pT = cmdCheck.CreateParameter();
                    pT.ParameterName = "@t";
                    pT.Value = tabla;
                    cmdCheck.Parameters.Add(pT);
                    var pC = cmdCheck.CreateParameter();
                    pC.ParameterName = "@c";
                    pC.Value = col;
                    cmdCheck.Parameters.Add(pC);

                    var existe = Convert.ToInt32(await cmdCheck.ExecuteScalarAsync()) > 0;
                    if (!existe)
                    {
                        using var cmdAlter = conn.CreateCommand();
                        cmdAlter.CommandText = $"ALTER TABLE `{tabla}` ADD COLUMN `{col}` {def}";
                        await cmdAlter.ExecuteNonQueryAsync();
                    }
                }

                _esquemaPreciosVerificado = true;
            }
            catch
            {
            }
            finally
            {
                _esquemaLock.Release();
            }
        }
    }
}