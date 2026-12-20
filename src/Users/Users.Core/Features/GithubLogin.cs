using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Users.Contracts.ReadModels;
using Users.Core.Clients.Github;
using Users.Core.Clients.IpApi;
using Users.Core.Database;
using Users.Core.Entities;
using Users.Core.ReadModels;
using Users.Core.Services;

namespace Users.Core.Features;

internal readonly record struct GithubLogin(
	[FromBody] GithubLogin.Credentials Body,
	HttpContext HttpContext,
	[FromServices] UsersDbContext DbContext,
	[FromServices] ITokenProvider TokenProvider,
	[FromServices] IIpApiClient IpApiClient,
	[FromServices] IGithubOAuthClient GithubOAuthClient,
	[FromServices] IGithubClient GithubClient,
	[FromServices] CookieTokenStorage CookieTokenStorage,
	[FromServices] UserRegistrationService UserRegistrationService)
{
	internal record Credentials(string Code);
}

internal sealed class GithubLoginEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "github-login";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.ProducesError(400,
			$"`{nameof(SharedErrors.ValidationError)}` with details or `{nameof(Errors.InvalidLoginCredentialsError)}`")
		.WithDescription($"Login with email and password. Returns `{nameof(UserReadModel)}` on success.")
		.AddValidation<GithubLogin.Credentials>();

	public static async Task<IResult> Handle([AsParameters] GithubLogin request, CancellationToken cancellationToken)
	{
		var token = await request.GithubOAuthClient.ExchangeCodeForToken(request.Body.Code);
		var githubUser = await request.GithubClient.GetUser(token.AccessToken);

		var user = await request.DbContext.Users.FirstOrDefaultAsync(x => x.Email == githubUser.Email, cancellationToken);
		if (user is null)
		{
			user = new User
			{
				Id = Guid.NewGuid(),
				Email = githubUser.Email,
				HashedPassword = HashingService.Hash(Guid.NewGuid().ToString()),
				LastLoggedInAt = DateTime.UtcNow,
			};
			await request.UserRegistrationService.Register(user, cancellationToken);
		}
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

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}

internal sealed class GithubLoginValidator : AbstractValidator<GithubLogin.Credentials>
{
	public GithubLoginValidator()
	{
		RuleFor(x => x.Code).NotEmpty();
	}
}