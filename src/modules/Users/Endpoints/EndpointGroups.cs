using Shared.Endpoints;

namespace Users.Endpoints;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Users = new("users", "Users");
	public static readonly EndpointGroup LoginLocations = new("users", "User login locations");
}
