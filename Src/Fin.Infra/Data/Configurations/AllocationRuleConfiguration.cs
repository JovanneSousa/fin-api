using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class AllocationRuleConfiguration : IEntityTypeConfiguration<AllocationRule>
{
    public void Configure(EntityTypeBuilder<AllocationRule> builder)
    {
        builder.ToTable("AllocationRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired();
        builder.Property(r => r.EssentialPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(r => r.WantPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(r => r.SavingsPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(r => r.MonthlyIncomeTarget).HasPrecision(18, 2);
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.UserId)
            .IsUnique()
            .HasDatabaseName("UX_AllocationRules_UserId");
    }
}
