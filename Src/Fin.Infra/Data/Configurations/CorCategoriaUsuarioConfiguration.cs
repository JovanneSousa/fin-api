using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class CorCategoriaUsuarioConfiguration : IEntityTypeConfiguration<CorCategoriaUsuario>
    {
        public void Configure(EntityTypeBuilder<CorCategoriaUsuario> builder)
        {
            builder.ToTable("CorCategoriaUsuarios");

            builder.HasKey(cc => new { cc.UserId, cc.CategoriaId });

            builder.Property(cc => cc.CorId)
                .IsRequired();

            builder.HasOne(cc => cc.Categoria)
                .WithMany(c => c.CorCategoriaUsuarios)
                .HasForeignKey(cc => cc.CategoriaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(cc => cc.Cor)
                .WithMany()
                .HasForeignKey(cc => cc.CorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(cc => cc.Usuario)
                .WithMany()
                .HasForeignKey(cc => cc.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
