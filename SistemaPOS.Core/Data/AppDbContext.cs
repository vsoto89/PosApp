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
        }
    }
}