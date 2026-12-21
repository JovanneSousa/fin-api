using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.CreditCardId).IsRequired();
        builder.Property(i => i.UserId).IsRequired();
        builder.Property(i => i.Competence).HasMaxLength(10).IsRequired();
        builder.Property(i => i.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(i => i.PaidAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(i => i.CarriedOverAmount).HasPrecision(18, 2).IsRequired();

        builder.HasOne(i => i.CreditCard)
            .WithMany(c => c.Invoices)
            .HasForeignKey(i => i.CreditCardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => new { i.CreditCardId, i.Competence })
            .IsUnique()
            .HasDatabaseName("UX_Invoices_CreditCardId_Competence");

        builder.HasIndex(i => new { i.UserId, i.Status })
            .HasDatabaseName("IX_Invoices_UserId_Status");
    }
}
