using Azure.Storage.Blobs;
using Community.Core;
using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Handlers;
using Community.Core.Realtime;
using Community.Core.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Shared.Endpoints;
using Shared.Services;
using Shared.ValueObjects;
using Users.Contracts;
using Users.Contracts.Events;

namespace Community.Tests.Infrastructure;

internal sealed class CommunityTestHost : IAsyncDisposable
{
	private readonly ServiceProvider _services;

	/// <param name="blobServiceClient">Required by requests that change avatars.</param>
	public CommunityTestHost(PostgresFixture postgres, BlobServiceClient? blobServiceClient = null)
	{
		Clock = new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));

		var services = new ServiceCollection();
		services.AddDbContext<CommunityDbContext>(options => options.UseNpgsql(postgres.ConnectionString));
		services.AddSingleton<TimeProvider>(Clock);
		services.AddSingleton<ISnowflakeIdProvider>(new SequentialSnowflakeIdProvider(Random.Shared.NextInt64(1, long.MaxValue / 2)));
		services.AddScoped<FriendshipsService>();
		services.AddLogging();
		services.AddSingleton<IRealtimePublisher>(Realtime);
		services.AddScoped<ChatRealtimeNotifier>();
		services.AddSingleton(Users);
		services.AddScoped<IUsersProvider, FakeUsersProvider>();
		// without Azurite the client only builds avatar URLs (no requests)
		services.AddSingleton(blobServiceClient ?? new BlobServiceClient("UseDevelopmentStorage=true"));
		services.AddSingleton<AvatarStorage>();
		services.AddSingleton<AvatarUrls>();

		_services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
	}

	public FakeTimeProvider Clock { get; }

	/// <summary>Real-time notifications published by the requests.</summary>
	public FakeRealtimePublisher Realtime { get; } = new();

	/// <summary>Users returned by <see cref="IUsersProvider" />.</summary>
	public FakeUsers Users { get; } = new();

	/// <summary>
	/// Registers the user in the (faked) Users module and consumes <see cref="UserRegistered" /> - the same way a new account reaches the Community module.
	/// The profile name is derived from the email: <c>{name}.{suffix}</c>.
	/// </summary>
	public async Task<UserId> CreateUser(string name, string suffix = "tester")
	{
		var userId = new UserId(Guid.NewGuid());
		Users.Add(userId, $"{name}.{suffix}@test.local");
		await ConsumeUserRegistered(userId);
		return userId;
	}

	/// <summary>Runs <see cref="UserRegisteredHandler" /> and saves changes the same way Wolverine's EF Core transactional middleware does.</summary>
	public Task ConsumeUserRegistered(UserId userId)
		=> Run(async services =>
		{
			var dbContext = services.GetRequiredService<CommunityDbContext>();
			var usersProvider = services.GetRequiredService<IUsersProvider>();
			await UserRegisteredHandler.Handle(new UserRegistered(userId), usersProvider, dbContext, CancellationToken.None);
			await dbContext.SaveChangesAsync();
		});

	public sealed class RequestServices(IServiceProvider services)
	{
		public CommunityDbContext DbContext => services.GetRequiredService<CommunityDbContext>();
		public ISnowflakeIdProvider IdProvider => services.GetRequiredService<ISnowflakeIdProvider>();
		public TimeProvider TimeProvider => services.GetRequiredService<TimeProvider>();
		public FriendshipsService FriendshipsService => services.GetRequiredService<FriendshipsService>();
		public ChatRealtimeNotifier RealtimeNotifier => services.GetRequiredService<ChatRealtimeNotifier>();
		public AvatarStorage AvatarStorage => services.GetRequiredService<AvatarStorage>();
		public AvatarUrls AvatarUrls => services.GetRequiredService<AvatarUrls>();
	}

	public async Task<IResult> Send<TRequest>(Func<RequestServices, TRequest> createRequest) where TRequest : struct
	{
		await using var scope = _services.CreateAsyncScope();
		var request = createRequest(new RequestServices(scope.ServiceProvider));
		return await Endpoint<TRequest>.Handle(request, CancellationToken.None);
	}

	private static class Endpoint<TRequest> where TRequest : struct
	{
		public static readonly Func<TRequest, CancellationToken, Task<IResult>> Handle = typeof(CommunityModule).Assembly.GetTypes()
			.Where(type => type.IsAssignableTo(typeof(IEndpointV2)))
			.Select(type => type.GetMethod("Handle", [typeof(TRequest), typeof(CancellationToken)]))
			.Single(method => method is not null)!
			.CreateDelegate<Func<TRequest, CancellationToken, Task<IResult>>>();
	}

	public async Task<T> Query<T>(Func<CommunityDbContext, Task<T>> query)
	{
		await using var scope = _services.CreateAsyncScope();
		return await query(scope.ServiceProvider.GetRequiredService<CommunityDbContext>());
	}

	public async Task<T> Run<T>(Func<IServiceProvider, Task<T>> action)
	{
		await using var scope = _services.CreateAsyncScope();
		return await action(scope.ServiceProvider);
	}

	public async Task Run(Func<IServiceProvider, Task> action)
	{
		await using var scope = _services.CreateAsyncScope();
		await action(scope.ServiceProvider);
	}

	public ValueTask DisposeAsync() => _services.DisposeAsync();
}