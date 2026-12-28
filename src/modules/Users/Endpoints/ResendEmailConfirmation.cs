using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Users.Contracts.ReadModels;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct ResendEmailConfirmation(
	[FromQuery] string Email,
	[FromServices] UsersDbContext DbContext,
	[FromServices] UserMailingService UserMailingService);

internal sealed class ResendEmailConfirmationEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "resend-email-confirmation";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.ProducesError(400,
			$"`{SharedErrors.Types.ValidationError}` with details or `{nameof(Errors.ResendConfirmationTimeLimitError)}`")
		.ProducesError(401, "`UnauthorizedError`")
		.WithDescription($"Resends email with confirmation link and returns `{nameof(UserReadModel)}`.");

	public static async Task<IResult> Handle([AsParameters] ResendEmailConfirmation request, CancellationToken cancellationToken)
	{
		var user = await request.DbContext.Users
			.ByEmail(request.Email)
			.FirstAsync(cancellationToken);

		if (user.EmailConfirmation.SentAt > DateTime.UtcNow.AddMinutes(-1))
			return Errors.ResendConfirmationTimeLimitError;

		user.SetupEmailConfirmation(request.Email);
		await request.DbContext.SaveChangesAsync(cancellationToken);

		await request.UserMailingService.ResendEmailConfirmation(user);

		return Results.NoContent();
	}
}