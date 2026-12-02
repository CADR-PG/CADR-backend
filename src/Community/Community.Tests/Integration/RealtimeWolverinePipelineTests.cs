using Community.Core;
using Community.Core.Realtime;
using Community.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Messaging;
using Shared.ValueObjects;
using Wolverine;
using Wolverine.AzureServiceBus;
using Wolverine.Configuration;
using Wolverine.Postgresql;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;
using Wolverine.Util;

namespace Community.Tests.Integration;

/// <summary>
/// Wolverine configuration of real-time notifications - the handler runs in the API only and the endpoints are not durable.
/// External transports are stubbed (no Azure Service Bus).
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class RealtimeWolverinePipelineTests(PostgresFixture postgres)
{
	private static readonly RealtimeSettings Settings = new() { InstanceId = "tests" };

	[Fact]
	public void RealtimeNotificationHasStableMessageTypeName()
		=> Assert.Equal("community.realtime-notification", typeof(RealtimeNotification).ToMessageTypeName());

	[Fact]
	public async Task ApiHandlesNotificationWithGeneratedHandlerAndDeliversItToConnectedUsers()
	{
		using var host = await StartApiHost();
		var registry = host.Services.GetRequiredService<RealtimeConnectionRegistry>();
		var alice = new UserId(Guid.NewGuid());
		var connection = registry.Connect(alice, bufferCapacity: 10);

		await host.Services.GetRequiredService<IMessageBus>()
			.InvokeAsync(new RealtimeNotification(Guid.NewGuid(), [alice, new UserId(Guid.NewGuid())], RealtimeEvents.ChatMessageCreated, "{}"));

		Assert.True(connection.Reader.TryRead(out var item));
		Assert.Equal(RealtimeEvents.ChatMessageCreated, item.EventType);
	}

	[Fact]
	public async Task ApiRealtimeEndpointsAreNotDurableDespiteDurabilityPolicies()
	{
		using var host = await StartApiHost();
		var endpoints = host.Services.GetRequiredService<IWolverineRuntime>().Options.Transports.AllEndpoints()
			.Where(endpoint => endpoint.Uri.ToString().Contains(RealtimeNotification.TopicName, StringComparison.Ordinal))
			.ToList();

		var listener = Assert.Single(endpoints, endpoint => endpoint.IsListener);
		Assert.EndsWith("/api-realtime-tests", listener.Uri.ToString(), StringComparison.Ordinal);
		Assert.Equal(EndpointMode.BufferedInMemory, listener.Mode);
		Assert.All(endpoints, endpoint => Assert.Equal(EndpointMode.BufferedInMemory, endpoint.Mode));
	}

	[Fact]
	public async Task MessageBrokerDoesNotHandleRealtimeNotifications()
	{
		var builder = Host.CreateApplicationBuilder();
		builder.UseWolverine(options =>
		{
			options.PersistMessagesWithPostgresql(postgres.ConnectionString, "wolverine_tests");
			options.ApplyMessageHandlingPolicies();
		});
		builder.Services.ConfigureWolverine(CommunityModule.ConfigureMessageHandlers);
		using var host = builder.Build();
		await host.StartAsync();

		var handlers = host.Services.GetRequiredService<HandlerGraph>();
		Assert.False(handlers.CanHandle(typeof(RealtimeNotification)));

		await host.StopAsync();
	}

	/// <summary>Same configuration as the API: durable outbox/inbox policies, then the module's real-time configuration.</summary>
	private async Task<IHost> StartApiHost()
	{
		var builder = Host.CreateApplicationBuilder();
		builder.UseWolverine(options =>
		{
			options.PersistMessagesWithPostgresql(postgres.ConnectionString, "wolverine_tests_api");
			options.Policies.UseDurableOutboxOnAllSendingEndpoints();
			options.Policies.UseDurableInboxOnAllListeners();
			options.UseAzureServiceBus("Endpoint=sb://cadr-tests.servicebus.windows.net/;SharedAccessKeyName=tests;SharedAccessKey=dGVzdHM=");
			options.StubAllExternalTransports();
		});
		builder.Services.AddSingleton<RealtimeConnectionRegistry>();
		builder.Services.ConfigureWolverine(options => CommunityModule.ConfigureRealtime(options, Settings));

		var host = builder.Build();
		await host.StartAsync();
		return host;
	}
}