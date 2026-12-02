using achiev_hub.Server.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace achiev_hub.Server.Infrastructure.Persistence.Configurations;

public class PasswordResetConfiguration : IEntityTypeConfiguration<PasswordReset>
{
    public void Configure(EntityTypeBuilder<PasswordReset> builder)
    {
        builder.ToTable("password_resets");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.SteamId)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.CodeHash)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(e => e.ExpiresAt).IsRequired();
        builder.Property(e => e.LastSentAt).IsRequired();
        builder.Property(e => e.VerifiedAt);

        builder.Property(e => e.ConsumeTokenHash)
            .HasMaxLength(512);

        builder.Property(e => e.ConsumeTokenExpiresAt);

        builder.Property(e => e.FailedAttempts)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.LockedUntil);

        builder.HasIndex(e => e.Email).IsUnique();
    }
}
