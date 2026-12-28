using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class MonthlySnapshotConfiguration : IEntityTypeConfiguration<MonthlySnapshot>
{
    public void Configure(EntityTypeBuilder<MonthlySnapshot> builder)
    {
        builder.ToTable("MonthlySnapshots");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.UserId).IsRequired();
        builder.Property(s => s.Competence).HasMaxLength(7).IsRequired();

        builder.Property(s => s.TotalCash).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.AvailableCash).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.ReservedCash).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.InvestmentsTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.CreditCardPassives).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.ActiveDebtsTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.NetWorth).HasPrecision(18, 2).IsRequired();

        builder.Property(s => s.TotalIncome).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.TotalExpense).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.SavingsAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.SavingsRate).HasPrecision(6, 2).IsRequired();
        builder.Property(s => s.CalculatedAt).IsRequired();

        builder.HasOne(s => s.Usuario)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.UserId, s.Competence })
            .IsUnique()
            .HasDatabaseName("UX_MonthlySnapshots_UserId_Competence");
    }
}
