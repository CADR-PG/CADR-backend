using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Shared.Modules;

public interface IModule
{
	public static abstract string Name { get; }

	/// <summary>Creates missing module resources after migrations, in the API and LocalSetup only.</summary>
	public Task InitializeInfrastructureAsync(IServiceProvider services, CancellationToken cancellationToken)
		=> Task.CompletedTask;

	/// <summary>Declares API publishing routes and Service Bus resources for Wolverine auto-provisioning.</summary>
	public void ConfigureApiMessaging(WolverineOptions options) { }

	/// <summary>Registers services specific to the API host.</summary>
	public void RegisterApi(IHostApplicationBuilder builder) { }

	/// <summary>Registers module message handlers and their dependencies in the message broker host.</summary>
	public void RegisterMessageBroker(IHostApplicationBuilder builder) { }

	/// <summary>
	/// Registers dependencies of module Azure Functions (defined in the module, e.g. <c>Functions/*Function.cs</c>)
	/// in the Functions worker host.
	/// </summary>
	public void RegisterFunctions(IHostApplicationBuilder builder) { }

	public void MapEndpoints(IEndpointRouteBuilder endpoints) { }
}