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
    }
}