using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Shared.Endpoints;

public static class Extensions
{
	public static void MapEndpoint<TEndpoint, TRequest>(this IEndpointRouteBuilder endpoints,
		Func<TRequest, CancellationToken, Task<IResult>> handler)
		where TEndpoint : IEndpoint
		where TRequest : struct
	{
		var group = TEndpoint.Group;
		var route = TEndpoint.Route;
		var pattern = route.Length == 0 ? group.Prefix : $"{group.Prefix}/{route}";
		var endpoint = endpoints.MapMethods(pattern, [TEndpoint.Method], handler)
			.WithTags(group.Tag)
			.WithSummary(typeof(TRequest).Name);

		TEndpoint.Configure(endpoint);
	}
}
