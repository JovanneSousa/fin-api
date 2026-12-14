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

            builder.HasIndex(t => new { t.UserId, t.DataMovimentacao })
                .IncludeProperties(t => new { t.Type, t.Valor })
                .HasDatabaseName("IX_Transactions_UserId_DataMovimentacao");

            builder.HasIndex(t => new { t.UserId, t.CategoriaId })
                .HasDatabaseName("IX_Transactions_UserId_CategoriaId");
        }
    }
}
