using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class InstallmentPlanConfiguration : IEntityTypeConfiguration<InstallmentPlan>
{
    public void Configure(EntityTypeBuilder<InstallmentPlan> builder)
    {
        builder.ToTable("InstallmentPlans");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.OriginalDescription).HasMaxLength(Transacao.MaxTituloLength).IsRequired();
        builder.Property(p => p.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.CategoryId).IsRequired();

        builder.HasOne<Usuario>()
            .WithMany(u => u.InstallmentPlans)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Category)
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.Wallet)
            .WithMany()
            .HasForeignKey(p => p.WalletId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.CreditCard)
            .WithMany()
            .HasForeignKey(p => p.CreditCardId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.UserId, p.Status })
            .HasDatabaseName("IX_InstallmentPlans_UserId_Status");
    }
}
