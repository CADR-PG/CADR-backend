using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.ValueObjects;
using Users.Entities;
using Users.ValueObjects;

namespace Users.Database.Configurations;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
	public void Configure(EntityTypeBuilder<RefreshToken> builder)
	{
		builder.HasKey(x => x.Id);
		builder.Property(x => x.Id)
			.HasConversion(x => x.Value, x => new TokenId(x));

		builder.Property(x => x.CreatedAt).IsRequired();
		builder.Property(x => x.ExpiresAt).IsRequired();
	}
}