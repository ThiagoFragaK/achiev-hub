using achiev_hub.Server.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace achiev_hub.Server.Infrastructure.Persistence.Configurations;

public class ManualSyncRateLimitConfiguration : IEntityTypeConfiguration<ManualSyncRateLimit>
{
    public void Configure(EntityTypeBuilder<ManualSyncRateLimit> builder)
    {
        builder.ToTable("manual_sync_rate_limits");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.UserId).IsRequired();
        builder.Property(e => e.Day).IsRequired();
        builder.Property(e => e.Count).IsRequired();
        builder.Property(e => e.LastSyncAt).IsRequired();

        builder.HasIndex(e => e.UserId).IsUnique();

        builder.HasOne(e => e.User)
            .WithOne()
            .HasForeignKey<ManualSyncRateLimit>(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
