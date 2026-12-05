using BabylonWealth.Core.Entities;
using BabylonWealth.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BabylonWealth.Infrastructure.Persistence.Configurations;

public class MonthlySpendingSummaryConfiguration : IEntityTypeConfiguration<MonthlySpendingSummary>
{
    public void Configure(EntityTypeBuilder<MonthlySpendingSummary> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.TotalSpent).HasPrecision(18, 2);
        builder.Property(s => s.MonthlyBudget).HasPrecision(18, 2);

        // One row per user per calendar month — also protects against two background ticks saving the same month.
        builder.HasIndex(s => new { s.UserId, s.Year, s.Month }).IsUnique();

        // Category amounts live in their own table, owned by (and deleted with) the summary.
        builder.OwnsMany(s => s.Categories, c =>
        {
            c.ToTable("MonthlySpendingCategoryAmounts");
            c.WithOwner().HasForeignKey("SummaryId");
            c.Property<Guid>("Id");
            c.HasKey("Id");
            c.Property(x => x.Category).IsRequired().HasMaxLength(100);
            c.Property(x => x.Amount).HasPrecision(18, 2);
        });
        builder.Navigation(s => s.Categories).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
