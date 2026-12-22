using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class CreditCardConfiguration : IEntityTypeConfiguration<CreditCard>
{
    public void Configure(EntityTypeBuilder<CreditCard> builder)
    {
        builder.ToTable("CreditCards");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.UserId).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(CreditCard.MaxNameLength).IsRequired();
        builder.Property(c => c.NormalizedName).HasMaxLength(CreditCard.MaxNameLength).IsRequired();
        builder.Property(c => c.Nickname).HasMaxLength(CreditCard.MaxNicknameLength);
        builder.Property(c => c.NormalizedNickname).HasMaxLength(CreditCard.MaxNicknameLength);
        builder.Property(c => c.LastFourDigits).HasMaxLength(4);
        builder.Property(c => c.CreditLimit).HasPrecision(18, 2).IsRequired();
        builder.Property(c => c.DefaultWalletId).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany(u => u.CreditCards)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.DefaultWallet)
            .WithMany()
            .HasForeignKey(c => c.DefaultWalletId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Cor)
            .WithMany()
            .HasForeignKey(c => c.CorId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => new { c.UserId, c.IsActive })
            .HasDatabaseName("IX_CreditCards_UserId_IsActive");

        builder.HasIndex(c => new { c.UserId, c.NormalizedName })
            .HasDatabaseName("IX_CreditCards_UserId_NormalizedName");
    }
}
