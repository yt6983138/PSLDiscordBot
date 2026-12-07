namespace PSLDiscordBot.Core.Services.Exceptions;

public enum SaveSourceUnavailableReason
{
	WrongAccountMode,
	LocalSaveMissing,
	NoCloudSaves,
}
/// <summary>
/// Thrown when the requested save source cannot be read. Expected outcomes are answered by the reply adapters.
/// </summary>
public sealed class SaveSourceUnavailableException : Exception
{
	public SaveSourceUnavailableReason Reason { get; }

	public SaveSourceUnavailableException(SaveSourceUnavailableReason reason)
		: base(reason.ToString())
	{
		this.Reason = reason;
	}
}
