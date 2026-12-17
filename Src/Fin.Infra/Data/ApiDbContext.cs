using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Data
{
    public class ApiDbContext : DbContext
    {
        public ApiDbContext(DbContextOptions<ApiDbContext> options) : base(options)
        {
        }

        public DbSet<Transacao> Transactions { get; set; }
        public DbSet<Categoria> Categories { get; set; }
        public DbSet<UserHiddenCategory> UserHiddenCategories { get; set; }
        public DbSet<Icon> Icon { get; set; }
        public DbSet<IconeCategoriaUsuario> IconeCategoriaUsuarios { get; set; }
        public DbSet<Cor> Cor { get; set; }
        public DbSet<CorCategoriaUsuario> CorCategoriaUsuarios { get; set; }
        public DbSet<Usuario> Usuarios { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ApplyConfigurationsFromAssembly(typeof(ApiDbContext).Assembly);
        }
    }
}
