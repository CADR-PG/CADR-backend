using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Entities.Library;
using Shop.Entities.Users;

namespace Shop.Database.Configurations;

internal sealed class ShopUserConguration : IEntityTypeConfiguration<ShopUser>
{
	public void Configure(EntityTypeBuilder<ShopUser> builder)
	{
		builder.ToTable(table => table.HasCheckConstraint("CK_ShopUsers_PrefferedCurrency_Allowed",
			"\"PrefferedCurrency\" IN ('PLN', 'EUR', 'USD')"));

		builder.HasKey(user => user.Id);
		builder.Property(user => user.Id).ValueGeneratedOnAdd();

		builder.Property(user => user.PrefferedCurrency).HasMaxLength(3);

		builder.HasMany(user => user.GamesLibrary)
			.WithOne()
			.HasForeignKey(entry => entry.UserId);
	}
}