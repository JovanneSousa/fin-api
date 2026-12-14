using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class CorConfiguration : IEntityTypeConfiguration<Cor>
    {
        public void Configure(EntityTypeBuilder<Cor> builder)
        {
            builder.ToTable("Cor");

            builder.HasKey(c => c.Id);

            builder.Property(c => c.Url)
                .HasMaxLength(50);
        }
    }
}
