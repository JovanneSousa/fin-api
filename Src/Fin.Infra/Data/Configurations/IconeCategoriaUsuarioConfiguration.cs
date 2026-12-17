using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class IconeCategoriaUsuarioConfiguration : IEntityTypeConfiguration<IconeCategoriaUsuario>
    {
        public void Configure(EntityTypeBuilder<IconeCategoriaUsuario> builder)
        {
            builder.ToTable("IconeCategoriaUsuarios");

            builder.HasKey(cu => new { cu.UserId, cu.CategoriaId });

            builder.Property(cu => cu.IconId)
                .IsRequired();

            builder.HasOne(cu => cu.Categoria)
                .WithMany(c => c.IconeCategoriaUsuario)
                .HasForeignKey(cu => cu.CategoriaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(cu => cu.Icone)
                .WithMany()
                .HasForeignKey(cu => cu.IconId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(cu => cu.Usuario)
                .WithMany()
                .HasForeignKey(cu => cu.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
