using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class RecurrenceAmountHistoryConfiguration : IEntityTypeConfiguration<RecurrenceAmountHistory>
{
    public void Configure(EntityTypeBuilder<RecurrenceAmountHistory> builder)
    {
        builder.ToTable("RecurrenceAmountHistories");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.RecurrenceRuleId).IsRequired();
        builder.Property(h => h.PreviousAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(h => h.NewAmount).HasPrecision(18, 2).IsRequired();

        builder.HasOne(h => h.RecurrenceRule)
            .WithMany(r => r.AmountHistory)
            .HasForeignKey(h => h.RecurrenceRuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(h => h.RecurrenceRuleId)
            .HasDatabaseName("IX_RecurrenceAmountHistories_RecurrenceRuleId");
    }
}
