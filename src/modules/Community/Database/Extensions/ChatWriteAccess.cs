using Shared.Endpoints.Results;

namespace Community.Database.Extensions;

internal static class ChatWriteAccess
{
	public const string ReadOnlyErrorCode = "Chat.ReadOnly";

	public static ErrorResult ReadOnlyError()
		=> new(ReadOnlyErrorCode, "This chat is read-only. Renew the friendship to write again.", 403);
}
