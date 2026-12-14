using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class IconConfiguration : IEntityTypeConfiguration<Icon>
    {
        public void Configure(EntityTypeBuilder<Icon> builder)
        {
            builder.ToTable("Icon");

            builder.HasKey(i => i.Id);

            builder.Property(i => i.Name)
                .HasMaxLength(100);

            builder.Property(i => i.Url)
                .HasMaxLength(255);
        }
    }
}
