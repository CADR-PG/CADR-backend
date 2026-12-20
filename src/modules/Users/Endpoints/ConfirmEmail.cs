using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.ValueObjects;
using Users.Contracts.ReadModels;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;

namespace Users.Endpoints;

internal readonly record struct ConfirmEmail(
	[FromQuery] string Email,
	[FromQuery] string Code,
	[FromServices] UsersDbContext DbContext)
{
	public record Data(string CurrentPassword, string NewPassword);
}

internal sealed class ConfirmEmailEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "confirm-email";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.ProducesError(400, $"`{nameof(Errors.InvalidEmailConfirmationCredentialsError)}`")
		.ProducesError(401, "`UnauthorizedError`")
		.WithDescription($"Changes current user password. Returns `{nameof(UserReadModel)}`.");

	public static async Task<IResult> Handle([AsParameters] ConfirmEmail request, CancellationToken cancellationToken)
	{
		var user = await request.DbContext.Users
			.Include(x => x.RefreshTokens)
			.ByEmail(request.Email)
			.FirstOrDefaultAsync(cancellationToken);

		if (user is null || !user.ConfirmEmail(request.Code))
			return Errors.InvalidEmailConfirmationCredentialsError;

		await request.DbContext.SaveChangesAsync(cancellationToken);

		var readModel = user.ToReadModel();
		return Results.NoContent();
	}
}