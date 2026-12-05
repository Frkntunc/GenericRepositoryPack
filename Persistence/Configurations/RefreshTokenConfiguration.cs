using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations
{
    public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.HasKey(t => t.Id);

            // SHA-256 hex = 64 karakter. Token her refresh'te hash ile arandığı için unique index.
            builder.Property(t => t.TokenHash).IsRequired().HasMaxLength(64).IsUnicode(false);
            builder.HasIndex(t => t.TokenHash).IsUnique();

            builder.Property(t => t.UserId).IsRequired().HasMaxLength(64);
            builder.HasIndex(t => t.UserId);
        }
    }
}
