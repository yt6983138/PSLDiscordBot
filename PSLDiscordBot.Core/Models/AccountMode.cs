namespace PSLDiscordBot.Core.Models;

/// <summary>
/// Persisted account state. Bit 0 (<see cref="International"/>) marks a binding to the discontinued international
/// service and is retained in local mode; bit 1 (<see cref="Local"/>) selects local mode. Cloud China is 0b00 (the default).
/// </summary>
[Flags]
public enum AccountMode
{
	China = 0b00,
	// reserved for stored rows: no longer assigned, and the value must not be reused
	International = 0b01,
	Local = 0b10,
}
