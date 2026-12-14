using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
    {
        public void Configure(EntityTypeBuilder<Usuario> builder)
        {
            builder.ToTable("Usuarios");

            builder.HasKey(u => u.Id);

            builder.Ignore(u => u.ValidationResult);

            builder.Property(u => u.Nome)
                .HasMaxLength(150);

            builder.Property(u => u.Email)
                .HasMaxLength(255);
        }
    }
}
