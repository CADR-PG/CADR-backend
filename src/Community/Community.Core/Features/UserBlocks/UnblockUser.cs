using Community.Core.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.ValueObjects;
using System.ComponentModel.DataAnnotations;

namespace Community.Core.Features.UserBlocks;

internal readonly record struct UnblockUser(
	CurrentUser CurrentUser,
	[FromBody] UnblockUser.Body Payload,
	[FromServices] CommunityDbContext DbContext
)
{
	internal sealed record Body([property: Required] UserId? UserId);
}

internal sealed class UnblockUserEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.UserBlocks;
	public static string Route => "unblock";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<UnblockUser.Body>()
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`")
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] UnblockUser request, CancellationToken cancellationToken)
	{
		var (currentUser, payload, dbContext) = request;
		var blockedUserId = payload.UserId!.Value;

		await dbContext.UserBlocks
			.Where(userBlock => userBlock.BlockerId == currentUser.Id && userBlock.BlockedId == blockedUserId)
			.ExecuteDeleteAsync(cancellationToken);

		return Results.NoContent();
	}
}
