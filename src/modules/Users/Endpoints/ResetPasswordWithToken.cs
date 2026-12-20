using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Users.Database;
using Users.Database.Extensions;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct ResetPasswordWithToken(
	[FromBody] ResetPasswordWithToken.Credentials Body,
	[FromServices] UsersDbContext DbContext)
{
	internal record Credentials(Guid Token, string Email, string Password);
}

internal sealed class ResetPasswordWithTokenEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "reset-password-with-token";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AllowAnonymous()
		.Produces(204)
		.ProducesError(400, $"`{nameof(SharedErrors.ValidationError)}` with details or `{Errors.InvalidPasswordResetToken.Type}`")
		.WithDescription("Sends email with reset password token, when given email is valid.")
		.AddValidation<ResetPasswordWithToken.Credentials>();

	public static async Task<IResult> Handle([AsParameters] ResetPasswordWithToken request, CancellationToken cancellationToken)
	{
		var user = await request.DbContext.Users
			.ByEmail(request.Body.Email)
			.WithPasswordResetToken(request.Body.Token)
			.FirstOrDefaultAsync(cancellationToken);

		if (user is null || user.PasswordResetExpiresAt < DateTime.UtcNow) return Errors.InvalidPasswordResetToken;

		user.PasswordResetToken = null;
		user.PasswordResetExpiresAt = null;
		user.HashedPassword = HashingService.Hash(request.Body.Password);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}
internal sealed class ResetPasswordWithTokenValidator : AbstractValidator<ResetPasswordWithToken.Credentials>
{
	public ResetPasswordWithTokenValidator()
	{
		RuleFor(x => x.Password)
			.MinimumLength(8);

		RuleFor(x => x.Email).MinimumLength(8);
	}
}