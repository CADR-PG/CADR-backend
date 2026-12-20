using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace Shared.Modules;

public static class Extensions
{
	public static void RegisterModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.Register(builder);
	}

	public static void RegisterMessageBrokerModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.RegisterMessageBroker(builder);
	}

	public static void RegisterFunctionsModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.RegisterFunctions(builder);
	}

	public static void MapEndpoints(this IEndpointRouteBuilder endpoints, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.MapEndpoints(endpoints);
	}
}
