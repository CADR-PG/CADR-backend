using Shared.Endpoints;

namespace Projects.Core.Features.Assets;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Assets = new("projects", "Project Assets");
}
