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
        }
    }
}