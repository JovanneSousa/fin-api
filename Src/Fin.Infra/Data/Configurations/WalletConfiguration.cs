using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("Wallets");
        builder.HasKey(w => w.Id);

        builder.Property(w => w.UserId).IsRequired();
        builder.Property(w => w.Name).HasMaxLength(Wallet.MaxNameLength).IsRequired();
        builder.Property(w => w.NormalizedName).HasMaxLength(Wallet.MaxNameLength).IsRequired();
        builder.Property(w => w.Nickname).HasMaxLength(Wallet.MaxNicknameLength);
        builder.Property(w => w.NormalizedNickname).HasMaxLength(Wallet.MaxNicknameLength);
        builder.Property(w => w.InitialBalance).HasPrecision(18, 2).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany(u => u.Wallets)
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(w => w.Cor)
            .WithMany()
            .HasForeignKey(w => w.CorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(w => w.Icon)
            .WithMany()
            .HasForeignKey(w => w.IconId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(w => new { w.UserId, w.NormalizedName })
            .HasDatabaseName("IX_Wallets_UserId_NormalizedName");

        builder.HasIndex(w => w.UserId)
            .IsUnique()
            .HasFilter("\"IsDefault\" = true")
            .HasDatabaseName("UX_Wallets_UserId_Default");
    }
}
