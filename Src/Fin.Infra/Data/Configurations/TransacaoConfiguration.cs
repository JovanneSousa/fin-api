using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class TransacaoConfiguration : IEntityTypeConfiguration<Transacao>
    {
        public void Configure(EntityTypeBuilder<Transacao> builder)
        {
            builder.ToTable("Transactions");

            builder.HasKey(t => t.Id);

            builder.Property(t => t.UserId)
                .IsRequired();

            builder.Property(t => t.CategoriaId)
                .IsRequired();

            builder.Property(t => t.Titulo)
                .HasMaxLength(255)
                .IsRequired();

            builder.Property(t => t.Valor)
                .HasPrecision(18, 2)
                .IsRequired();

            builder.Property(t => t.Competence)
                .HasMaxLength(10)
                .IsRequired()
                .HasDefaultValue(string.Empty);

            builder.Property(t => t.IdempotencyKey)
                .HasMaxLength(128);

            builder.HasOne<Usuario>()
                .WithMany(u => u.transacaos)
                .HasForeignKey(t => t.UserId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(t => t.Categoria)
                .WithMany(c => c.Transacoes)
                .HasForeignKey(t => t.CategoriaId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.ParentTransaction)
                .WithMany()
                .HasForeignKey(t => t.ParentTransactionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(t => t.Wallet)
                .WithMany(w => w.Transactions)
                .HasForeignKey(t => t.WalletId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.Invoice)
                .WithMany(i => i.Transactions)
                .HasForeignKey(t => t.InvoiceId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.InstallmentPlan)
                .WithMany(p => p.Transactions)
                .HasForeignKey(t => t.InstallmentPlanId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(t => t.RecurrenceRule)
                .WithMany(r => r.Transactions)
                .HasForeignKey(t => t.RecurrenceRuleId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(t => t.RelatedTransaction)
                .WithMany()
                .HasForeignKey(t => t.RelatedTransactionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(t => new { t.UserId, t.DataMovimentacao })
                .IncludeProperties(t => new { t.Type, t.Valor, t.Status, t.Nature })
                .HasDatabaseName("IX_Transactions_UserId_DataMovimentacao");

            builder.HasIndex(t => new { t.UserId, t.CategoriaId })
                .HasDatabaseName("IX_Transactions_UserId_CategoriaId");

            builder.HasIndex(t => new { t.UserId, t.WalletId, t.Status })
                .HasDatabaseName("IX_Transactions_UserId_WalletId_Status");

            builder.HasIndex(t => new { t.UserId, t.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL")
                .HasDatabaseName("UX_Transactions_UserId_IdempotencyKey");

            builder.HasIndex(t => new { t.RecurrenceRuleId, t.Competence })
                .IsUnique()
                .HasFilter("\"RecurrenceRuleId\" IS NOT NULL")
                .HasDatabaseName("UX_Transactions_RecurrenceRuleId_Competence");

            builder.HasIndex(t => t.RelatedTransactionId)
                .HasDatabaseName("IX_Transactions_RelatedTransactionId");
        }
    }
}
