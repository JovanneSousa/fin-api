using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class CategoryBudgetConfiguration : IEntityTypeConfiguration<CategoryBudget>
{
    public void Configure(EntityTypeBuilder<CategoryBudget> builder)
    {
        builder.ToTable("CategoryBudgets");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.UserId).IsRequired();
        builder.Property(b => b.CategoryId).IsRequired();
        builder.Property(b => b.Competence).HasMaxLength(7).IsRequired();
        builder.Property(b => b.PlannedAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(b => b.WarningThresholdPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();

        builder.HasOne(b => b.Category)
            .WithMany()
            .HasForeignKey(b => b.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(b => new { b.UserId, b.CategoryId, b.Competence })
            .IsUnique()
            .HasDatabaseName("UX_CategoryBudgets_UserId_CategoryId_Competence");

        builder.HasIndex(b => new { b.UserId, b.Competence })
            .HasDatabaseName("IX_CategoryBudgets_UserId_Competence");
    }
}
