using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class CategoriaConfiguration : IEntityTypeConfiguration<Categoria>
    {
        public void Configure(EntityTypeBuilder<Categoria> builder)
        {
            builder.ToTable("Categories");

            builder.HasKey(c => c.Id);

            builder.Property(c => c.Name)
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(c => c.IsSystem)
                .HasDefaultValue(false)
                .IsRequired();

            builder.HasOne(c => c.IconePadrao)
                .WithMany(i => i.Categorias)
                .HasForeignKey(c => c.IconId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(c => c.CorPadrao)
                .WithMany(c => c.Categorias)
                .HasForeignKey(c => c.CorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Usuario>()
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(c => new { c.UserId, c.IsDefault })
                .HasDatabaseName("IX_Categories_UserId_IsDefault");
        }
    }
}
