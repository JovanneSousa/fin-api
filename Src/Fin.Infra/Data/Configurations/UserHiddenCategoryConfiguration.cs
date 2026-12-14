using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fin.Infra.Data.Configurations
{
    public class UserHiddenCategoryConfiguration : IEntityTypeConfiguration<UserHiddenCategory>
    {
        public void Configure(EntityTypeBuilder<UserHiddenCategory> builder)
        {
            builder.ToTable("UserHiddenCategories");

            builder.HasKey(uhc => new { uhc.UserId, uhc.CategoryId });

            builder.HasOne(uhc => uhc.Usuario)
                .WithMany()
                .HasForeignKey(uhc => uhc.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(uhc => uhc.Category)
                .WithMany()
                .HasForeignKey(uhc => uhc.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
