using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Shared.Endpoints;

namespace API.Documentation;

/// <summary>
/// Documents the events of a Server-Sent Events stream (<see cref="ServerSentEventMetadata" />) as <c>oneOf</c> variants
/// of the <c>text/event-stream</c> response - one variant per event with its <c>event</c>, <c>id</c> and <c>data</c> fields.
/// Data types are registered in the document components, so they are listed among the other models.
/// </summary>
/// <remarks>
/// OpenAPI 3.2 describes event streams with <c>itemSchema</c>, but Microsoft.OpenApi supports only OpenAPI 3.0 and 3.1 so far.
/// </remarks>
internal sealed class ServerSentEventsOperationTransformer : IOpenApiOperationTransformer
{
	public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
	{
		var events = context.Description.ActionDescriptor.EndpointMetadata
			.OfType<ServerSentEventMetadata>()
			.ToList();

		if (events.Count == 0) return;

		var variants = new List<IOpenApiSchema>(events.Count);
		foreach (var serverSentEvent in events)
			variants.Add(await CreateEventSchema(serverSentEvent, context, cancellationToken));

		operation.Responses ??= [];
		operation.Responses[$"{StatusCodes.Status200OK}"] = new OpenApiResponse
		{
			Description = $"Server-Sent Events: {string.Join(", ", events.Select(serverSentEvent => $"`{serverSentEvent.EventType}`"))}",
			Content = new Dictionary<string, OpenApiMediaType>
			{
				[ServerSentEventsExtensions.ContentType] = new() { Schema = new OpenApiSchema { OneOf = variants } }
			}
		};
	}

	private static async Task<IOpenApiSchema> CreateEventSchema(ServerSentEventMetadata serverSentEvent,
		OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
	{
		var properties = new Dictionary<string, IOpenApiSchema>
		{
			["event"] = new OpenApiSchema { Type = JsonSchemaType.String, Const = serverSentEvent.EventType },
			["id"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Event identifier." },
		};

		if (serverSentEvent.DataType is { } dataType)
			properties["data"] = await GetOrCreateComponent(dataType, context, cancellationToken);

		return new OpenApiSchema
		{
			Title = serverSentEvent.EventType,
			Description = serverSentEvent.Description,
			Type = JsonSchemaType.Object,
			Properties = properties,
			Required = new HashSet<string>(properties.Keys.Where(property => property != "id"), StringComparer.Ordinal)
		};
	}

	/// <summary>Reference to the data type registered in the document components - the same schema as in the HTTP responses.</summary>
	private static async Task<IOpenApiSchema> GetOrCreateComponent(Type type, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
		=> ToReference(await context.GetOrCreateSchemaAsync(type, cancellationToken: cancellationToken), context.Document!);

	/// <summary>
	/// <see cref="OpenApiOperationTransformerContext.GetOrCreateSchemaAsync" /> returns the schema with nested types inlined -
	/// ASP.NET Core only marks schemas of named types with <c>x-schema-id</c>. Replaces them with references to components
	/// (registered when missing), the same way as in HTTP request and response bodies.
	/// </summary>
	private static IOpenApiSchema ToReference(IOpenApiSchema schema, OpenApiDocument document)
	{
		if (schema is not OpenApiSchema openApiSchema) return schema;

		if (openApiSchema.Properties is { } properties)
		{
			foreach (var name in properties.Keys.ToList())
				properties[name] = ToReference(properties[name], document);
		}

		if (openApiSchema.Items is { } items)
			openApiSchema.Items = ToReference(items, document);

		if (openApiSchema.Metadata?.TryGetValue("x-schema-id", out var id) is not true || id is not string { Length: > 0 } schemaId)
			return openApiSchema;

		if (document.Components?.Schemas?.ContainsKey(schemaId) is not true)
			document.AddComponent(schemaId, openApiSchema);

		var reference = new OpenApiSchemaReference(schemaId, document);

		return openApiSchema.Metadata.TryGetValue("x-is-nullable-property", out var isNullable) && isNullable is true
			? new OpenApiSchema { OneOf = [new OpenApiSchema { Type = JsonSchemaType.Null }, reference] }
			: reference;
	}
}