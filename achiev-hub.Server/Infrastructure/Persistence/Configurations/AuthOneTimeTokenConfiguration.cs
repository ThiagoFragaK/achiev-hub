using achiev_hub.Server.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace achiev_hub.Server.Infrastructure.Persistence.Configurations;

public class AuthOneTimeTokenConfiguration : IEntityTypeConfiguration<AuthOneTimeToken>
{
    public void Configure(EntityTypeBuilder<AuthOneTimeToken> builder)
    {
        builder.ToTable("auth_one_time_tokens");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Purpose)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.Key)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.Payload)
            .HasColumnType("text");

        builder.Property(e => e.ExpiresAt).IsRequired();
        builder.Property(e => e.ConsumedAt);

        builder.HasIndex(e => new { e.Purpose, e.Key }).IsUnique();
        builder.HasIndex(e => e.ExpiresAt);
    }
}
