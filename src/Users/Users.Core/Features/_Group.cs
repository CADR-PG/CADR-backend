using Shared.Endpoints;

namespace Users.Core.Features;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Users = new("users", "Users");
}
