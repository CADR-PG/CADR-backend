using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Users.Contracts.ReadModels;
using Users.Core.Clients.IpApi;
using Users.Core.Database;
using Users.Core.Entities;
using Users.Core.ReadModels;
using Users.Core.Services;

namespace Users.Core.Features;

internal readonly record struct Login(
	[FromBody] Login.Credentials Body,
	HttpContext HttpContext,
	[FromServices] UsersDbContext DbContext,
	[FromServices] ITokenProvider TokenProvider,
	[FromServices] IIpApiClient IpApiClient,
	[FromServices] UserMailingService UserMailingService,
	[FromServices] CookieTokenStorage CookieTokenStorage)
{
	internal record Credentials(string Email, string Password);
}

internal sealed class LoginEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "login";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserReadModel>()
		.ProducesError(400,
			$"`{nameof(Shared.Endpoints.SharedErrors.ValidationError)}` with details or `{nameof(Errors.InvalidLoginCredentialsError)}`")
		.WithDescription($"Login with email and password. Returns `{nameof(UserReadModel)}` on success.")
		.AddValidation<Login.Credentials>();

	public static async Task<IResult> Handle([AsParameters] Login request, CancellationToken cancellationToken)
	{
		var (email, password) = request.Body;

		var user = await request.DbContext.Users
			.Include(x => x.RefreshTokens)
			.Include(x => x.UserLocationLogs)
			.FirstOrDefaultAsync(x => x.Email == email, cancellationToken);
		if (user is null || !HashingService.IsValid(password, user.HashedPassword))
			return Errors.InvalidLoginCredentialsError;

		var ipAddress = request.HttpContext.GetClientIpAddress();
		var ipAddressLocation = await request.IpApiClient.GetIpAddressGeolocationData(ipAddress);

		var tokens = request.TokenProvider.Generate(user);
		var refreshToken = CookieTokenStorage.GetRefreshToken(request.HttpContext);
		if (await request.TokenProvider.GetTokenIdentifiers(refreshToken) is { } tokenIdentifiers)
			user.Refresh(tokenIdentifiers.TokenId, tokens, ipAddressLocation);
		else
			user.Login(tokens, ipAddressLocation);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		request.CookieTokenStorage.SetTokenCookies(request.HttpContext, tokens);

		try
		{
			var lastUserLoginLocation = user.UserLocationLogs.MaxBy(x => x.OccuredAt);

			var userSafeAccessPoints = await request.DbContext.UserSafeAccessPoints
				.Where(x => x.UserId == user.Id)
				.ToListAsync(cancellationToken);

			if (lastUserLoginLocation is null || userSafeAccessPoints.All(x => UserLocationLog.CalculateDistanceKm(x, lastUserLoginLocation) > x.Radius))
				await request.UserMailingService.SendUserLoggedIn(user);
		}
#pragma warning disable CA1031
		catch
#pragma warning restore CA1031
		{
			// ignored
		}

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}

internal sealed class LoginValidator : AbstractValidator<Login.Credentials>
{
	public LoginValidator()
	{
		RuleFor(x => x.Email).NotEmpty().EmailAddress();
		RuleFor(x => x.Password).NotEmpty();
	}
}