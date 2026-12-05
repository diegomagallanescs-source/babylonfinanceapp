using BabylonWealth.Core.Entities;
using BabylonWealth.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BabylonWealth.Infrastructure.Persistence.Configurations;

public class PlaidItemConfiguration : IEntityTypeConfiguration<PlaidItem>
{
    public void Configure(EntityTypeBuilder<PlaidItem> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.PlaidItemId).IsRequired().HasMaxLength(100);
        builder.Property(p => p.EncryptedAccessToken).IsRequired().HasMaxLength(1000);
        builder.Property(p => p.InstitutionId).HasMaxLength(100);
        builder.Property(p => p.InstitutionName).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Environment).IsRequired().HasMaxLength(20);

        builder.HasIndex(p => new { p.UserId, p.PlaidItemId });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
