using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Shared.Endpoints;

public interface IEndpoint
{
	static abstract void Register(IEndpointRouteBuilder endpoints);
}

public interface IHttpRequestHandler<in TRequest> where TRequest : IHttpRequest
{
	Task<IResult> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface IHttpRequest;

public interface IEndpointV2
{
	static abstract EndpointGroup Group { get; }

	/// <summary>Route relative to the group prefix. Use string.Empty for the group root.</summary>
	static abstract string Route { get; }
	internal static abstract string Method { get; }
	static abstract void Configure(RouteHandlerBuilder endpoint);
}

public interface IGetEndpoint : IEndpointV2
{
	static string IEndpointV2.Method => HttpMethods.Get;
}

public interface IPostEndpoint : IEndpointV2
{
	static string IEndpointV2.Method => HttpMethods.Post;
}

public interface IPutEndpoint : IEndpointV2
{
	static string IEndpointV2.Method => HttpMethods.Put;
}

public interface IPatchEndpoint : IEndpointV2
{
	static string IEndpointV2.Method => HttpMethods.Patch;
}

public interface IDeleteEndpoint : IEndpointV2
{
	static string IEndpointV2.Method => HttpMethods.Delete;
}
