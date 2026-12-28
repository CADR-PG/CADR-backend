using Wolverine;
using Wolverine.AzureServiceBus;

namespace Shared.Messaging;

/// <summary>One Service Bus subscription provisioned by the API and consumed by the broker.</summary>
public sealed class BrokerSubscription(string topic, string moduleName, bool requiresSession = false)
{
	private readonly string _name = moduleName.ToLowerInvariant();

	public void Declare(WolverineOptions options)
	{
		var transport = options.Transports.GetOrCreate<AzureServiceBusTransport>();
		var subscription = transport.Topics[topic].FindOrCreateSubscription(_name);
		subscription.Options.RequiresSession = requiresSession;
	}

	public AzureServiceBusSubscriptionListenerConfiguration Listen(WolverineOptions options)
	{
		var listener = options.ListenToAzureServiceBusSubscription(_name).FromTopic(topic);
		if (requiresSession)
			listener.RequireSessions();

		return listener;
	}
}
