using Shared.Endpoints;

namespace Users.Core.Features.LoginLocations;

internal static class EndpointGroups
{
	public static readonly EndpointGroup LoginLocations = new("users", "User login locations");
}
