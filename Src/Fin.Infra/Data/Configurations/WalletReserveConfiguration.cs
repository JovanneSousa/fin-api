using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class WalletReserveConfiguration : IEntityTypeConfiguration<WalletReserve>
{
    public void Configure(EntityTypeBuilder<WalletReserve> builder)
    {
        builder.ToTable("WalletReserves");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired();
        builder.Property(r => r.WalletId).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(WalletReserve.MaxNameLength).IsRequired();
        builder.Property(r => r.NormalizedName).HasMaxLength(WalletReserve.MaxNameLength).IsRequired();
        builder.Property(r => r.CurrentAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.TargetAmount).HasPrecision(18, 2);

        builder.HasOne(r => r.Wallet)
            .WithMany(w => w.Reserves)
            .HasForeignKey(r => r.WalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Cor)
            .WithMany()
            .HasForeignKey(r => r.CorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(r => r.Icon)
            .WithMany()
            .HasForeignKey(r => r.IconId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(r => new { r.UserId, r.WalletId, r.IsActive })
            .HasDatabaseName("IX_WalletReserves_UserId_WalletId_IsActive");
    }
}
