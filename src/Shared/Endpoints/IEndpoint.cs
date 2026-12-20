using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Shared.Endpoints;

public interface IEndpoint
{
	static abstract EndpointGroup Group { get; }

	/// <summary>Route relative to the group prefix. Use string.Empty for the group root.</summary>
	static abstract string Route { get; }
	internal static abstract string Method { get; }
	static abstract void Configure(RouteHandlerBuilder endpoint);
}

public interface IGetEndpoint : IEndpoint
{
	static string IEndpoint.Method => HttpMethods.Get;
}

public interface IPostEndpoint : IEndpoint
{
	static string IEndpoint.Method => HttpMethods.Post;
}

public interface IPutEndpoint : IEndpoint
{
	static string IEndpoint.Method => HttpMethods.Put;
}

public interface IPatchEndpoint : IEndpoint
{
	static string IEndpoint.Method => HttpMethods.Patch;
}

public interface IDeleteEndpoint : IEndpoint
{
	static string IEndpoint.Method => HttpMethods.Delete;
}
