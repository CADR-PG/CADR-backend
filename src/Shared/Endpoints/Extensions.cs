using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Shared.Endpoints;

public static class Extensions
{
	public static RouteHandlerBuilder MapGet<TRequest, THandler>(this IEndpointRouteBuilder endpoints, string template)
		where TRequest : IHttpRequest
		where THandler : IHttpRequestHandler<TRequest> =>
		endpoints.MapGet(template, async (
					[FromServices] THandler handler,
					[AsParameters] TRequest query,
					CancellationToken cancellationToken) =>
				await handler.Handle(query, cancellationToken))
			.WithSummary(typeof(TRequest).Name);

	public static RouteHandlerBuilder MapPost<TRequest, THandler>(this IEndpointRouteBuilder endpoints, string template)
		where TRequest : IHttpRequest
		where THandler : IHttpRequestHandler<TRequest> =>
		endpoints.MapPost(template, async (
					[FromServices] THandler handler,
					[AsParameters] TRequest query,
					CancellationToken cancellationToken) =>
				await handler.Handle(query, cancellationToken))
			.WithSummary(typeof(TRequest).Name);

	public static RouteHandlerBuilder MapPut<TRequest, THandler>(this IEndpointRouteBuilder endpoints, string template)
		where TRequest : IHttpRequest
		where THandler : IHttpRequestHandler<TRequest> =>
		endpoints.MapPut(template, async (
					[FromServices] THandler handler,
					[AsParameters] TRequest query,
					CancellationToken cancellationToken) =>
				await handler.Handle(query, cancellationToken))
			.WithSummary(typeof(TRequest).Name);

	public static RouteHandlerBuilder MapPath<TRequest, THandler>(this IEndpointRouteBuilder endpoints, string template)
		where TRequest : IHttpRequest
		where THandler : IHttpRequestHandler<TRequest> =>
		endpoints.MapPatch(template, async (
					[FromServices] THandler handler,
					[AsParameters] TRequest query,
					CancellationToken cancellationToken) =>
				await handler.Handle(query, cancellationToken))
			.WithSummary(typeof(TRequest).Name);


	public static RouteHandlerBuilder MapDelete<TRequest, THandler>(this IEndpointRouteBuilder endpoints,
		string template)
		where TRequest : IHttpRequest
		where THandler : IHttpRequestHandler<TRequest> =>
		endpoints.MapDelete(template, async (
					[FromServices] THandler handler,
					[AsParameters] TRequest query,
					CancellationToken cancellationToken) =>
				await handler.Handle(query, cancellationToken))
			.WithSummary(typeof(TRequest).Name);

	public static void MapEndpoint<TEndpoint, TRequest>(this IEndpointRouteBuilder endpoints,
		Func<TRequest, CancellationToken, Task<IResult>> handler)
		where TEndpoint : IEndpointV2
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

	public static IEndpointRouteBuilder Map<TEndpoint>(this IEndpointRouteBuilder endpoints)
		where TEndpoint : IEndpoint
	{
		TEndpoint.Register(endpoints);
		return endpoints;
	}
}