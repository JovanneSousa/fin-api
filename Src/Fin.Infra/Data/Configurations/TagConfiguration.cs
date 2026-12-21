using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.UserId).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(Tag.MaxNameLength).IsRequired();
        builder.Property(t => t.NormalizedName).HasMaxLength(Tag.MaxNameLength).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany(u => u.Tags)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(t => t.Cor)
            .WithMany()
            .HasForeignKey(t => t.CorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(t => new { t.UserId, t.NormalizedName })
            .IsUnique()
            .HasDatabaseName("UX_Tags_UserId_NormalizedName");
    }
}
