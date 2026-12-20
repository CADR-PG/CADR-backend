using Users.Contracts.ReadModels;
using Users.Entities;

namespace Users.ReadModels;

internal static class UserReadModelMapping
{
	public static UserReadModel ToReadModel(this User user)
		=> new(user.Id, user.Email, user.EmailConfirmation.IsConfirmed, user.LastLoggedInAt);
}