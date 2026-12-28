using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Entities.Catalog;

namespace Shop.Database.Configurations;

internal sealed class GameConfiguration : IEntityTypeConfiguration<Game>
{
	public void Configure(EntityTypeBuilder<Game> builder)
	{
		builder.HasKey(game => game.Id);
		builder.Property(game => game.Id).ValueGeneratedOnAdd();

		builder.Property(game => game.Title).IsRequired();
		builder.Property(game => game.Description).IsRequired();

		builder.Property(game => game.CreatedAt).IsRequired();
		builder.Property(game => game.UpdatedAt).IsRequired(false);

		builder.Property(game => game.State).IsRequired();
		builder.Property(game => game.AuthorId).IsRequired();
		builder.Property(game => game.ActiveVersionId).IsRequired(false);

	}
}