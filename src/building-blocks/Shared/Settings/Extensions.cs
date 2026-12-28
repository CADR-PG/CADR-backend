using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Exceptions;
using System.ComponentModel.DataAnnotations;

namespace Shared.Settings;

public static class Extensions
{
	public static T GetSettings<T>(this IConfiguration configuration, T? defaults = null) where T : class, ISettings
	{
		var settings = configuration.GetSection(T.SectionName).Get<T>() ?? defaults
			?? throw new CadrException($"Missing configuration section `{T.SectionName}`.");

		var errors = new List<ValidationResult>();
		if (!Validator.TryValidateObject(settings, new ValidationContext(settings), errors, validateAllProperties: true))
			throw new CadrException($"Invalid configuration section `{T.SectionName}`: {string.Join("; ", errors)}");

		return settings;
	}

	/// <summary>Use the same validated startup settings for host configuration and IOptions consumers.</summary>
	public static T AddSettingsWithOptions<T>(this IServiceCollection services, IConfiguration configuration, T? defaults = null)
		where T : class, ISettings
	{
		var settings = configuration.GetSettings(defaults);
		services.AddSingleton(Options.Create(settings));
		return settings;
	}
}
