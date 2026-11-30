using System.CommandLine;

namespace PSLDiscordBot.Framework;

/// <summary>
/// the callback signature is used by program argument parsing dynamically, so it must be kept in sync
/// </summary>
/// <typeparam name="TOption"></typeparam>
/// <typeparam name="TPlugin"></typeparam>
/// <param name="value"></param>
/// <param name="result"></param>
/// <param name="plugin"></param>
/// <param name="isSet"></param>
/// <returns></returns>
public delegate ValueTask CommandOptionCallback<TOption, TPlugin>(TOption? value, ParseResult result, TPlugin plugin, bool isSet)
	where TPlugin : IPlugin<TPlugin>;
public sealed class CommandRegistrar
{
	/// <summary>
	/// please only register options using <see cref="RegisterOptions{TOption, TPlugin}(Option{TOption}, CommandOptionCallback{TOption, TPlugin})"/>,
	/// manual registration will be invoked early (right after <see cref="IPlugin{TSelf}.RegisterArguments(WebApplicationBuilder, CommandRegistrar)"/>)
	/// </summary>
	public RootCommand RootCommand { get; }

	internal Dictionary<Option, Delegate> Callbacks { get; } = [];

	public CommandRegistrar(RootCommand command)
	{
		this.RootCommand = command;
	}

	public void RegisterOptions<TOption, TPlugin>(Option<TOption> option, CommandOptionCallback<TOption, TPlugin> callback)
		where TPlugin : IPlugin<TPlugin>
	{
		this.RootCommand.Add(option);
		this.Callbacks.Add(option, callback);
	}
}
