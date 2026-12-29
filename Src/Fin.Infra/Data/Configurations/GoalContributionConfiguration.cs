using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class GoalContributionConfiguration : IEntityTypeConfiguration<GoalContribution>
{
    public void Configure(EntityTypeBuilder<GoalContribution> builder)
    {
        builder.ToTable("GoalContributions");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.GoalId).IsRequired();
        builder.Property(c => c.UserId).IsRequired();
        builder.Property(c => c.Type).IsRequired();
        builder.Property(c => c.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(c => c.Date).IsRequired();
        builder.Property(c => c.Notes).HasMaxLength(GoalContribution.MaxNotesLength);
        builder.Property(c => c.CreatedAt).IsRequired();

        builder.HasOne(c => c.Goal)
            .WithMany(g => g.Contributions)
            .HasForeignKey(c => c.GoalId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.GoalId, c.Date })
            .HasDatabaseName("IX_GoalContributions_GoalId_Date");
    }
}
