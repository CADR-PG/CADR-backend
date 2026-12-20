using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace API.Documentation;

internal class RequestBodySchemaTransformer : IOpenApiSchemaTransformer
{
	// Requests are structs; qualify their nested models (e.g. Register.Credentials and BuyGame.Result).
	internal static string? GetSchemaName(Type type) => type.DeclaringType is { IsValueType: true } request
		? $"{request.Name}.{type.Name}"
		: null;

	public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
	{
		if (GetSchemaName(context.JsonTypeInfo.Type) is { } name)
			schema.Title = name;

		return Task.CompletedTask;
	}
}
