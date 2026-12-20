using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Users.Contracts.ReadModels;
using Users.Core.Database;
using Users.Core.ReadModels;

namespace Users.Core.Features;

internal readonly record struct GetCurrentUser(
	CurrentUser CurrentUser,
	[FromServices] UsersDbContext DbContext);

internal sealed class GetCurrentUserEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "me";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<UserReadModel>()
		.ProducesError(401, "`UnauthorizedError`")
		.WithDescription($"Get current logged in user. Returns `{nameof(UserReadModel)}`.");

	public static async Task<IResult> Handle([AsParameters] GetCurrentUser request, CancellationToken cancellationToken)
	{
		var user = await request.DbContext.Users
			.FirstAsync(x => x.Id == request.CurrentUser.Id, cancellationToken);

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}