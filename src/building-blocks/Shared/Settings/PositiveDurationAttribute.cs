using System.ComponentModel.DataAnnotations;

namespace Shared.Settings;

[AttributeUsage(AttributeTargets.Property)]
public sealed class PositiveDurationAttribute() : ValidationAttribute("{0} must be a positive duration.")
{
	public override bool IsValid(object? value) => value is TimeSpan duration && duration > TimeSpan.Zero;
}
