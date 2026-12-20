using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Shared.Endpoints;

public readonly record struct EndpointGroup(string Prefix, string Tag);

public static class EndpointGroupExtensions
{
	public static RouteHandlerBuilder MapGet(this IEndpointRouteBuilder endpoints, EndpointGroup group, Delegate handler)
		=> endpoints.MapGet(group, null, handler);

	public static RouteHandlerBuilder MapGet(this IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, Delegate handler)
		=> Map(endpoints, group, route, HttpMethods.Get, handler);

	public static RouteHandlerBuilder MapPost(this IEndpointRouteBuilder endpoints, EndpointGroup group, Delegate handler)
		=> endpoints.MapPost(group, null, handler);

	public static RouteHandlerBuilder MapPost(this IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, Delegate handler)
		=> Map(endpoints, group, route, HttpMethods.Post, handler);

	public static RouteHandlerBuilder MapPut(this IEndpointRouteBuilder endpoints, EndpointGroup group, Delegate handler)
		=> endpoints.MapPut(group, null, handler);

	public static RouteHandlerBuilder MapPut(this IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, Delegate handler)
		=> Map(endpoints, group, route, HttpMethods.Put, handler);

	public static RouteHandlerBuilder MapPatch(this IEndpointRouteBuilder endpoints, EndpointGroup group, Delegate handler)
		=> endpoints.MapPatch(group, null, handler);

	public static RouteHandlerBuilder MapPatch(this IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, Delegate handler)
		=> Map(endpoints, group, route, HttpMethods.Patch, handler);

	public static RouteHandlerBuilder MapDelete(this IEndpointRouteBuilder endpoints, EndpointGroup group, Delegate handler)
		=> endpoints.MapDelete(group, null, handler);

	public static RouteHandlerBuilder MapDelete(this IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, Delegate handler)
		=> Map(endpoints, group, route, HttpMethods.Delete, handler);

	private static RouteHandlerBuilder Map(IEndpointRouteBuilder endpoints, EndpointGroup group, string? route, string method, Delegate handler)
	{
		var handle = handler.Method;
		if (!handle.IsStatic || handle.ReturnType != typeof(Task<IResult>) ||
			handle.GetParameters() is not [var request, var token] || token.ParameterType != typeof(CancellationToken) ||
			!request.ParameterType.IsValueType || Nullable.GetUnderlyingType(request.ParameterType) is not null)
		{
			throw new ArgumentException($"{handle.DeclaringType}.{handle.Name} must be static Task<IResult> Handle(TRequest, CancellationToken) with a struct request.", nameof(handler));
		}

		var pattern = string.IsNullOrEmpty(route) ? group.Prefix : $"{group.Prefix}/{route}";
		return endpoints.MapMethods(pattern, [method], handler)
			.WithTags(group.Tag)
			.WithSummary(request.ParameterType.Name);
	}
}
