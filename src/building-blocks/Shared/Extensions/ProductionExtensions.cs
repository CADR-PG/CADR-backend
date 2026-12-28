using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Exceptions;

namespace Shared.Extensions;

public static class ProductionExtensions
{
	public static void AddProductionServices(this IHostApplicationBuilder builder)
	{
		var vaultName = builder.Configuration["KeyVaultName"];
		if (string.IsNullOrWhiteSpace(vaultName))
			throw new CadrException("`KeyVaultName` is required in production.");

		builder.Configuration.AddAzureKeyVault(new Uri($"https://{vaultName}.vault.azure.net/"), new DefaultAzureCredential());
		builder.Services.AddOpenTelemetry().UseAzureMonitor();
	}
}
