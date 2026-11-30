using Microsoft.Extensions.DependencyInjection.Extensions;
using PSLDiscordBot.Framework.BuiltInServices;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics;

namespace PSLDiscordBot.Framework;

public class Program
{
	private readonly LifetimeService _lifetimeService;
	private readonly PluginResolveService _pluginResolveService;
	private readonly CommandResolveService _commandResolveService;
	private readonly WebApplicationBuilder _builder;

	private readonly string[] _args;

	// startup/shutdown order: see "The Plugin System" in Documentation/Developing.md

	public static Task<int> Main(string[] args) => new Program(args).MainAsync();

	public Program(string[] args)
	{
		this._args = args;
		this._builder = WebApplication.CreateBuilder(args);

		this._lifetimeService = new();
		this._commandResolveService = new(this._lifetimeService, this._builder);
		this._pluginResolveService = new();
	}

	private async Task<int> MainAsync()
	{
		try
		{
			return await this.RunAsync();
		}
		finally
		{
			// releases a blocked Windows SIGTERM handler, the process dies as soon as that returns
			this._lifetimeService.SignalExitCompleted();
		}
	}
	private async Task<int> RunAsync()
	{
		this._builder.Services.AddSingleton<ILifetimeService>(this._lifetimeService)
			.AddSingleton<IPluginResolveService>(this._pluginResolveService)
			.AddSingleton<ICommandResolveService>(this._commandResolveService)
			.AddMvc();

		this._pluginResolveService.LoadAllPlugins();

		string[] aspNetBuiltInCommands = ["--urls", "--environment", "--contentRoot", "--webRoot", "--applicationName", "--shutdownTimeoutSeconds"];
		Option<bool> debugOption = new("--requireDebugger") { Description = "Wait for debugger before going next" };
		RootCommand rootCommand = [with("PSLDiscordBot.Framework"),
			.. aspNetBuiltInCommands.Select(x => new Option<string?>(x) { Description = $"ASP.NET Core built-in command" }),
			debugOption
		];
		CommandRegistrar registrar = new(rootCommand);

		await this._pluginResolveService.RegisterArgumentAll(this._builder, registrar);

		ParseResult parseResult = rootCommand.Parse(this._args);

		if (parseResult.GetValue(debugOption))
		{
			Console.WriteLine("Framework: Waiting for debugger to attach...");
			while (!Debugger.IsAttached)
				await Task.Delay(100);
			Console.WriteLine("Framework: Debugger attached.");
		}

		if (parseResult.Errors.Count > 0 || parseResult.Action?.ClearsParseErrors == true)
		{
			// early return if there are parse errors, or if the action clears parse errors (e.g. --help, --version stuff)
			return parseResult.Invoke();
		}
		// we have no errors there :D do an invoke for early hooks (e.g. custom do thing then exit commands)
		int earlyHookExitCode = await parseResult.InvokeAsync();
		if (earlyHookExitCode != 0)
			return earlyHookExitCode;

		await this._pluginResolveService.LoadAll(this._builder);
		this._commandResolveService.LoadEverything();

		MvcConfigurationService mvcService = new();

		this._builder.Services.AddSingleton<IDiscordClientService, DiscordClientService>()
			.AddSingleton<IMvcConfigurationService>(mvcService);

		// after all plugin Load calls so nothing registers over it; removing the default makes the replacement the only one
		this._builder.Services.RemoveAll<IHostLifetime>()
			.AddSingleton<IHostLifetime>(provider => new SignalHostLifetime(
				this._lifetimeService,
				provider.GetRequiredService<IHostApplicationLifetime>(),
				provider.GetRequiredService<ILogger<SignalHostLifetime>>()));

		WebApplication app = this._builder.Build();
		this._lifetimeService.Attach(
			app.Services.GetRequiredService<IHostApplicationLifetime>(),
			app.Services.GetRequiredService<ILogger<LifetimeService>>());
		this._commandResolveService.Attach(app.Services);

		await this._pluginResolveService.SetupAll(app);
		mvcService.ApplyMiddleware(app);

		foreach ((PluginDescriptor descriptor, IPlugin plugin) in this._pluginResolveService.PluginInstances)
		{
			Type type = plugin.GetType();
			foreach ((Option? option, Delegate? @delegate) in registrar.Callbacks)
			{
				Type delegateType = @delegate.GetType();
				if (delegateType.GetGenericTypeDefinition() != typeof(CommandOptionCallback<,>)
					|| delegateType.GenericTypeArguments.Length != 2
					|| delegateType.GenericTypeArguments[1] != type) // TPlugin
				{
					continue;
				}

				OptionResult? parsedOption = parseResult.GetResult(option);
				/// note: the signature is linked to <see cref="CommandOptionCallback{TOption, TPlugin}"/>
				await (ValueTask)@delegate.DynamicInvoke(parsedOption?.GetValueOrDefault<object?>(), parseResult, plugin, parsedOption?.Implicit != true)!;
			}
		}

		this._commandResolveService.SetupEverything();

		(bool success, Exception? ex) = await app.Services.GetRequiredService<IDiscordClientService>().TryStartBotAsync();
		if (!success)
		{
			Console.WriteLine("Framework: Failed to start bot client. Will now unload and exit.");
			Console.WriteLine($"Exception: {ex}");
			await this._pluginResolveService.UnloadAll(app, false);
			return 1;
		}

		ILogger<Program> logger = app.Services.GetRequiredService<ILogger<Program>>();

		await this._lifetimeService.RaiseAfterMainInitializeAsync(logger);

		await app.RunAsync().ContinueWith(_ => { });

		await this._lifetimeService.RaiseBeforeMainExitingAsync(logger);

		await this._pluginResolveService.UnloadAll(app, true);
		return 0;
	}
}
