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
using Users.Core.Services;

namespace Users.Core.Features;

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
			.FirstAsync(x => x.Email == request.Email, cancellationToken);

		if (user.EmailConfirmation.SentAt > DateTime.UtcNow.AddMinutes(-1))
			return Errors.ResendConfirmationTimeLimitError;

		user.SetupEmailConfirmation(request.Email);
		await request.DbContext.SaveChangesAsync(cancellationToken);

		await request.UserMailingService.ResendEmailConfirmation(user);

		return Results.NoContent();
	}
}