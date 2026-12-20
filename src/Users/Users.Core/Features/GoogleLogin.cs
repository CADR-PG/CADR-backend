using FluentValidation;
using Google.Apis.Auth;
using Google.Apis.Auth.OAuth2.Flows;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.Settings;
using System.Text.Json;
using Users.Contracts.ReadModels;
using Users.Core.Clients.IpApi;
using Users.Core.Database;
using Users.Core.Entities;
using Users.Core.ReadModels;
using Users.Core.Services;
using Users.Core.Settings;

namespace Users.Core.Features;

internal readonly record struct GoogleLogin(
	[FromBody] GoogleLogin.Credentials Body,
	HttpContext HttpContext,
	[FromServices] UsersDbContext DbContext,
	[FromServices] ITokenProvider TokenProvider,
	[FromServices] IIpApiClient IpApiClient,
	[FromServices] GoogleAuthorizationCodeFlow.Initializer FlowInitializer,
	[FromServices] CookieTokenStorage CookieTokenStorage,
	[FromServices] UserRegistrationService UserRegistrationService)
{
	internal record Credentials(string Code);
}

internal sealed class GoogleLoginEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "google-login";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.ProducesError(400,
			$"`{nameof(Shared.Endpoints.SharedErrors.ValidationError)}` with details or `{nameof(Errors.InvalidLoginCredentialsError)}`")
		.WithDescription($"Login with email and password. Returns `{nameof(UserReadModel)}` on success.")
		.AddValidation<GoogleLogin.Credentials>();

	public static async Task<IResult> Handle([AsParameters] GoogleLogin request, CancellationToken cancellationToken)
	{
		using var flow = new GoogleAuthorizationCodeFlow(request.FlowInitializer);
		var token = await flow.ExchangeCodeForTokenAsync(
			userId: null,
			code: request.Body.Code,
			redirectUri: "postmessage",
			CancellationToken.None
		);

		var payload = await GoogleJsonWebSignature.ValidateAsync(token!.IdToken);
		var user = await request.DbContext.Users.FirstOrDefaultAsync(x => x.Email == payload.Email, cancellationToken);
		if (user is null)
		{
			user = new User()
			{
				Id = Guid.NewGuid(),
				Email = payload.Email,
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

internal sealed class GoogleLoginValidator : AbstractValidator<GoogleLogin.Credentials>
{
	public GoogleLoginValidator()
	{
		RuleFor(x => x.Code).NotEmpty();
	}
}