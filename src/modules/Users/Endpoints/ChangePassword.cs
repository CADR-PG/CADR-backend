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

internal readonly record struct ChangePassword(
	[FromBody] ChangePassword.Data Body,
	CurrentUser CurrentUser,
	[FromServices] UsersDbContext DbContext)
{
	public record Data(string CurrentPassword, string NewPassword);
}

internal sealed class ChangePasswordEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "change-password";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<UserReadModel>()
		.ProducesError(400, $"{nameof(SharedErrors.ValidationError)}` with details or `{nameof(Errors.InvalidCurrentPasswordError)}`")
		.ProducesError(401, "`UnauthorizedError`")
		.WithDescription($"Changes current user password. Returns `{nameof(UserReadModel)}`.")
		.AddValidation<ChangePassword.Data>();

	public static async Task<IResult> Handle([AsParameters] ChangePassword request, CancellationToken cancellationToken)
	{
		var (currentPassword, newPassword) = request.Body;

		var user = await request.DbContext.Users
			.Include(x => x.RefreshTokens)
			.ById(request.CurrentUser.Id)
			.FirstOrDefaultAsync(cancellationToken);

		if (user is null || !HashingService.IsValid(currentPassword, user.HashedPassword))
			return Errors.InvalidCurrentPasswordError;

		user.HashedPassword = HashingService.Hash(newPassword);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePassword.Data>
{
	public ChangePasswordValidator()
	{
		RuleFor(x => x.NewPassword)
			.MinimumLength(8);
	}
}