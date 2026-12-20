using Shared.Endpoints;

namespace Projects.Core.Features.Assets.Files;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Files = new("projects", "Projects Assets - Files");
}
