using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class FinancialGoalConfiguration : IEntityTypeConfiguration<FinancialGoal>
{
    public void Configure(EntityTypeBuilder<FinancialGoal> builder)
    {
        builder.ToTable("FinancialGoals");
        builder.HasKey(g => g.Id);

        builder.Property(g => g.UserId).IsRequired();
        builder.Property(g => g.Name).HasMaxLength(FinancialGoal.MaxNameLength).IsRequired();
        builder.Property(g => g.NormalizedName).HasMaxLength(FinancialGoal.MaxNameLength).IsRequired();
        builder.Property(g => g.Nickname).HasMaxLength(FinancialGoal.MaxNicknameLength);
        builder.Property(g => g.NormalizedNickname).HasMaxLength(FinancialGoal.MaxNicknameLength);
        builder.Property(g => g.Description).HasMaxLength(FinancialGoal.MaxDescriptionLength);
        builder.Property(g => g.TargetAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(g => g.CurrentAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(g => g.StartDate).IsRequired();
        builder.Property(g => g.LinkType).IsRequired();
        builder.Property(g => g.Status).IsRequired();
        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.UpdatedAt).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(g => g.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(g => g.Wallet)
            .WithMany()
            .HasForeignKey(g => g.WalletId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.WalletReserve)
            .WithMany()
            .HasForeignKey(g => g.WalletReserveId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.Cor)
            .WithMany()
            .HasForeignKey(g => g.CorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.Icon)
            .WithMany()
            .HasForeignKey(g => g.IconId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(g => new { g.UserId, g.Status })
            .HasDatabaseName("IX_FinancialGoals_UserId_Status");

        builder.HasIndex(g => new { g.UserId, g.NormalizedName })
            .HasDatabaseName("IX_FinancialGoals_UserId_NormalizedName");
    }
}
