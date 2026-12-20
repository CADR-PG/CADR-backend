using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Users.Database;
using Users.Database.Extensions;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct SendPasswordResetEmail(
	[FromBody] SendPasswordResetEmail.Credentials Body,
	[FromServices] UsersDbContext DbContext,
	[FromServices] UserMailingService UserMailingService)
{
	internal record Credentials(string Email);
}

internal sealed class SendPasswordResetEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "send-reset-password-email";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AllowAnonymous()
		.Produces(204)
		.WithDescription("Sends email with reset password token, when given email is valid.");

	public static async Task<IResult> Handle([AsParameters] SendPasswordResetEmail request, CancellationToken cancellationToken)
	{
		var user = await request.DbContext.Users
			.ByEmail(request.Body.Email)
			.FirstOrDefaultAsync(cancellationToken);

		if (user is null) return Results.NoContent();

		user.PasswordResetToken = Guid.NewGuid();
		user.PasswordResetExpiresAt = DateTime.UtcNow.AddHours(1);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		// TODO xxx
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
		request.UserMailingService.SendResetPassword(user);
#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

		return Results.NoContent();
	}
}