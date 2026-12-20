using Community.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.ValueObjects;
using System.ComponentModel.DataAnnotations;

namespace Community.Core.Features.Friends;

internal readonly record struct RemoveFriend(
	CurrentUser CurrentUser,
	RemoveFriend.Body Payload,
	[FromServices] FriendshipsService FriendshipsService
)
{
	internal sealed record Body([property: Required] UserId? FriendId);
}

internal sealed class RemoveFriendEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Friends;
	public static string Route => "remove";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<RemoveFriend.Body>()
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`")
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] RemoveFriend request, CancellationToken cancellationToken)
	{
		var (currentUser, payload, friendshipsService) = request;

		await friendshipsService.EndFriendshipIfExists(currentUser.Id, payload.FriendId!.Value, cancellationToken);

		return Results.NoContent();
	}
}
