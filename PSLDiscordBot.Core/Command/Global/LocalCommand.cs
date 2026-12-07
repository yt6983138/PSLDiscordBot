using PSLDiscordBot.Core.Models.LocalImport;

namespace PSLDiscordBot.Core.Command.Global;

[AddToGlobal]
public partial class LocalCommand : CommandBase
{
	private readonly SaveService _saveService;
	private readonly OwnedSingleUseCache<LocalScoreDraft> _workflowStore;
	private readonly OwnedSingleUseCache<StagedLocalImport> _importStore;
	private readonly LocalImportService _importService;
	private readonly AvatarHashMapService _avatarHashMapService;
	private readonly AccountService _accountService;
	private readonly LocalSaveService _localSaveService;

	public LocalCommand(
		IServiceProvider provider,
		SaveService saveService,
		OwnedSingleUseCache<LocalScoreDraft> workflowStore,
		OwnedSingleUseCache<StagedLocalImport> importStore,
		LocalImportService importService,
		AvatarHashMapService avatarHashMapService,
		AccountService accountService,
		LocalSaveService localSaveService) : base(provider)
	{
		this._saveService = saveService;
		this._workflowStore = workflowStore;
		this._importStore = importStore;
		this._importService = importService;
		this._avatarHashMapService = avatarHashMapService;
		this._accountService = accountService;
		this._localSaveService = localSaveService;
	}

	public override OneOf<string, LocalizedString> PSLName => this._localization[PSLLocalCommandKey.LocalName];
	public override OneOf<string, LocalizedString> PSLDescription => this._localization[PSLLocalCommandKey.LocalDescription];

	public override SlashCommandBuilder CompleteBuilder => this.BasicBuilder;

	protected override IReadOnlyList<CommandNode> CreateChildren() =>
	[
		new ProfileNode(this),
		new ChallengeNode(this),
		new CurrencyNode(this),
		new ScoreGroup(this),
		new ImportGroup(this),
	];
}
