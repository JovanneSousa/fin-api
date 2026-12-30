using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class WalletReserveMovementConfiguration : IEntityTypeConfiguration<WalletReserveMovement>
{
    public void Configure(EntityTypeBuilder<WalletReserveMovement> builder)
    {
        builder.ToTable("WalletReserveMovements");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.UserId)
            .IsRequired();

        builder.Property(m => m.WalletId)
            .IsRequired();

        builder.Property(m => m.WalletReserveId)
            .IsRequired();

        builder.Property(m => m.Type)
            .IsRequired();

        builder.Property(m => m.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(m => m.Competence)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(m => m.OccurredAt)
            .IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Wallet)
            .WithMany()
            .HasForeignKey(m => m.WalletId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.WalletReserve)
            .WithMany()
            .HasForeignKey(m => m.WalletReserveId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => new { m.UserId, m.Competence })
            .HasDatabaseName("IX_WalletReserveMovements_UserId_Competence");

        builder.HasIndex(m => new { m.WalletReserveId, m.OccurredAt })
            .HasDatabaseName("IX_WalletReserveMovements_WalletReserveId_OccurredAt");
    }
}
