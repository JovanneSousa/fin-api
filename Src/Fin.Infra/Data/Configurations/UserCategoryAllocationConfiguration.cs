using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class UserCategoryAllocationConfiguration : IEntityTypeConfiguration<UserCategoryAllocation>
{
    public void Configure(EntityTypeBuilder<UserCategoryAllocation> builder)
    {
        builder.ToTable("UserCategoryAllocations");
        builder.HasKey(a => new { a.UserId, a.CategoryId });

        builder.Property(a => a.Bucket)
            .IsRequired();

        builder.Property(a => a.UpdatedAt)
            .IsRequired();

        builder.HasOne(a => a.Categoria)
            .WithMany(c => c.UserCategoryAllocations)
            .HasForeignKey(a => a.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Usuario)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
