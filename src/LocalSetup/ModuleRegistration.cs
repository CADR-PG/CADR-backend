using Community;
using Microsoft.Extensions.Hosting;
using Payments.Stripe;
using Projects;
using Shared;
using Shop;
using Users;

namespace LocalSetup;

internal static class ModuleRegistration
{
	// Migration order matters: Users checks for a pre-existing Community schema.
	public static ApplicationContext CreateContext(IHostApplicationBuilder builder) => new([
		new UsersModule(builder),
		new CommunityModule(builder),
		new PaymentsStripeModule(builder),
		new ProjectsModule(builder),
		new ShopModule(builder)
	]);
}
