using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class RecurrenceRuleConfiguration : IEntityTypeConfiguration<RecurrenceRule>
{
    public void Configure(EntityTypeBuilder<RecurrenceRule> builder)
    {
        builder.ToTable("RecurrenceRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired();
        builder.Property(r => r.Title).HasMaxLength(RecurrenceRule.MaxTitleLength).IsRequired();
        builder.Property(r => r.CurrentAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.CategoryId).IsRequired();
        builder.Property(r => r.LastGeneratedCompetence).HasMaxLength(10);

        builder.HasOne<Usuario>()
            .WithMany(u => u.RecurrenceRules)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Category)
            .WithMany()
            .HasForeignKey(r => r.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Wallet)
            .WithMany()
            .HasForeignKey(r => r.WalletId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.CreditCard)
            .WithMany()
            .HasForeignKey(r => r.CreditCardId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.UserId, r.Status })
            .HasDatabaseName("IX_RecurrenceRules_UserId_Status");
    }
}
