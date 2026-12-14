using Microsoft.AspNetCore.OpenApi;
using Scalar.AspNetCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;

namespace API.Documentation;

internal static class Extensions
{
	public static void AddDocumentation(this IServiceCollection services)
	{
		services.AddEndpointsApiExplorer();
		services.AddOpenApi(options =>
		{
			options.CreateSchemaReferenceId = typeInfo =>
			{
				var type = typeInfo.Type;
				if (type.IsNested && type.DeclaringType!.IsAssignableTo(typeof(IHttpRequest)))
					return $"{type.DeclaringType.Name}.{type.Name}";

				return OpenApiOptions.CreateDefaultSchemaReferenceId(typeInfo);
			};
			options.AddSchemaTransformer<RequestBodySchemaTransformer>();
			options.AddOperationTransformer<ResponseBodyOperationTransformer>();
			options.AddOperationTransformer<ServerSentEventsOperationTransformer>();
		});
	}

	public static void MapDocumentation(this WebApplication app)
	{
		app.MapOpenApi();
		app.MapScalarApiReference("/docs", options => options
			.WithTitle("CADR API")
			.WithTheme(ScalarTheme.Default)
			.WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Axios)
			.WithDotNetFlag());
	}

}