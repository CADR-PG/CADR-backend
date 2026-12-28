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
using Users.Entities;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct Register(
	[FromBody] Register.Credentials Body,
	[FromServices] UsersDbContext DbContext,
	[FromServices] UserRegistrationService UserRegistrationService,
	[FromServices] UserMailingService UserMailingService)
{
	internal sealed record Credentials(string Email, string Password);
}

internal sealed class RegisterEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "register";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.ProducesError(400, $"`{SharedErrors.Types.ValidationError}` with details or `{nameof(Errors.EmailAlreadyTakenError)}`")
		.WithDescription("Register new user. User will receive an email with activation link.")
		.AddValidation<Register.Credentials>();

	public static async Task<IResult> Handle([AsParameters] Register request, CancellationToken cancellationToken)
	{
		var (email, password) = request.Body;

		var existingUser = await request.DbContext.Users.ByEmail(email).FirstOrDefaultAsync(cancellationToken);
		if (existingUser is not null) return Errors.EmailAlreadyTakenError;

		var user = new User
		{
			Id = Guid.NewGuid(),
			Email = email,
			HashedPassword = HashingService.Hash(password),
			LastLoggedInAt = DateTime.UtcNow,
		};

		user.SetupEmailConfirmation(email);

		await request.UserRegistrationService.Register(user, cancellationToken);

		// TODO: remove fire & forget
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
		request.UserMailingService.SendUserCreatedEmailConfirmation(user);
#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

		return Results.NoContent();
	}
}

internal sealed class RegisterValidator : AbstractValidator<Register.Credentials>
{
	public RegisterValidator()
	{
		RuleFor(x => x.Email).NotEmpty().EmailAddress();
		RuleFor(x => x.Password).MinimumLength(8);
	}
}