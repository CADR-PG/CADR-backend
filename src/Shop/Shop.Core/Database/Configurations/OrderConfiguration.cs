using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Core.Entities.Shopping.Order;

namespace Shop.Core.Database.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
	public void Configure(EntityTypeBuilder<Order> builder)
	{
		builder.HasKey(order => order.Id);

		builder.Property(order => order.UserId).IsRequired();
		builder.Property(order => order.Status).IsRequired();
		builder.Property(order => order.CreatedAt).IsRequired();
		builder.Property(order => order.Currency).HasMaxLength(3);
		builder.Property(order => order.CheckoutSessionId).HasMaxLength(255);

		builder.HasIndex(order => order.CheckoutSessionId).IsUnique();
		builder.HasIndex(order => new { order.UserId, order.GameId });
	}
}