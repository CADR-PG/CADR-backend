using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Users.Contracts.ReadModels;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct ChangeEmail(
	[FromBody] ChangeEmail.Data Body,
	CurrentUser CurrentUser,
	[FromServices] UsersDbContext DbContext,
	[FromServices] UserMailingService UserMailingService)
{
	public record Data(string NewEmail);
}

internal sealed class ChangeEmailEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "change-email";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<UserReadModel>()
		.ProducesError(400, $"`{SharedErrors.Types.ValidationError}` with details or `{nameof(Errors.EmailAlreadyTakenError)}`")
		.ProducesError(401, "`UnauthorizedError`")
		.WithDescription($"Changes current user email. Sends email with confirmation link and returns `{nameof(UserReadModel)}`.")
		.AddValidation<ChangeEmail.Data>();

	public static async Task<IResult> Handle([AsParameters] ChangeEmail request, CancellationToken cancellationToken)
	{
		var newEmail = request.Body.NewEmail.ToLowerInvariant();

		var emailAlreadyTaken = await request.DbContext.Users.ByEmail(newEmail).AnyAsync(cancellationToken);
		if (emailAlreadyTaken) return Errors.EmailAlreadyTakenError;

		var user = await request.DbContext.Users
			.ById(request.CurrentUser.Id)
			.FirstAsync(cancellationToken);

		user.Email = newEmail;
		user.SetupEmailConfirmation(request.Body.NewEmail);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		// TODO: remove fire & forget
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
		request.UserMailingService.SendChangeEmailConfirmation(user);
#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}

internal sealed class ChangeEmailValidator : AbstractValidator<ChangeEmail.Data>
{
	public ChangeEmailValidator()
	{
		RuleFor(x => x.NewEmail).MinimumLength(8);
	}
}