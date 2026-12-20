using Microsoft.EntityFrameworkCore;
using Projects.Entities;
using Shared.ValueObjects;
using Users.Contracts.Database.Configurations;

namespace Projects.Database;

internal sealed class ProjectsDbContext(DbContextOptions<ProjectsDbContext> dbContextOptions) : DbContext(dbContextOptions)
{
	public DbSet<Project> Projects { get; init; } = null!;
	public DbSet<AssetsDirectory> AssetsDirectories { get; init; } = null!;
	public DbSet<AssetsFile> AssetsFiles { get; init; } = null!;

	protected override void OnModelCreating(ModelBuilder builder)
	{
		builder.HasDefaultSchema(ProjectsModule.Name);
		builder.ApplyConfigurationsFromAssembly(typeof(ProjectsDbContext).Assembly);
		builder.ApplyConfiguration(new UserReferenceConfiguration());

		base.OnModelCreating(builder);
	}

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
	{
		configurationBuilder
			.Properties<UserId>()
			.HaveConversion<UserIdConverter>();
	}
}