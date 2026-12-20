using Shared.Endpoints;

namespace Projects.Endpoints;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Assets = new("projects", "Project Assets");
	public static readonly EndpointGroup Projects = new("projects", "Projects");
	public static readonly EndpointGroup Directories = new("projects", "Projects Assets - Directories");
	public static readonly EndpointGroup Files = new("projects", "Projects Assets - Files");
}
