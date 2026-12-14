using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RCynQ.Core.Config;
using RCynQ.Core.Enums;
using RCynQ.Localization;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.ViewModels.Formatting;
using RCynQ.UI.ViewModels.Items;

namespace RCynQ.UI.ViewModels.Setup;

/// <summary>
/// First-run setup: creates or repairs <c>syncbridge.json</c> so the UI can start the service in the chosen role.
/// </summary>
public sealed partial class SetupViewModel : ObservableObject
{
    /// <summary>The dialog service.</summary>
    private readonly IDialogService _dialogs;

    /// <summary>The node identifier.</summary>
    [ObservableProperty]
    private string _nodeId = string.Empty;

    /// <summary>Whether the role is fixed to Workstation: the setup of a further Workstation profile.</summary>
    [ObservableProperty]
    private bool _isRoleLocked;

    /// <summary>The identifier of the profile appended to the offered node identifier, or <see langword="null"/>.</summary>
    private string? _nodeIdSuffix;

    /// <summary>The display name.</summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>The role.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PathLabel), nameof(IsPathVisible), nameof(IsTokenVisible), nameof(RoleHint), nameof(IsEndpointModeVisible), nameof(IsEndpointPortVisible))]
    private NodeRole _selectedRole = NodeRole.Workstation;

    /// <summary>The working copy or repository path.</summary>
    [ObservableProperty]
    private string _path = string.Empty;

    /// <summary>The service port.</summary>
    [ObservableProperty]
    private decimal _listenPort = 18443;

    /// <summary>The shared link token.</summary>
    [ObservableProperty]
    private string _linkToken = string.Empty;

    /// <summary>How neighbours reach this node.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEndpointPortVisible), nameof(EndpointHint))]
    private EndpointModeOption _selectedEndpointMode = null!;

    /// <summary>The TCP port of the direct endpoint.</summary>
    [ObservableProperty]
    private decimal _endpointPort = 18444;

    /// <summary>The problem to show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    /// <summary>What happened before the setup opened (the reset of the node that ran here), or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    private string? _notice;

    /// <summary>Whether the configuration is being written.</summary>
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>The port of the local service a node gets when nothing else says otherwise.</summary>
    private const int DEFAULT_LISTEN_PORT = 18443;

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The port of the local service offered to a new node.</summary>
    private readonly int _defaultListenPort;

    /// <summary>The configuration file of the active profile.</summary>
    private readonly IActiveConfigPath _configPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="configPath">The configuration file to create or update.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="language">The language selector shown in the corner of the setup, or <see langword="null"/>.</param>
    /// <param name="defaultListenPort">
    /// The port of the local service offered to a new node: the one the application already talks to, so a node set up
    /// again after a reset answers where the application looks for it.
    /// </param>
    public SetupViewModel(ILocalizer localizer, string configPath, IDialogService dialogs, LanguageViewModel? language = null, int defaultListenPort = DEFAULT_LISTEN_PORT)
        : this(localizer, configPath is null ? throw new ArgumentNullException(nameof(configPath)) : new ActiveConfigPath(configPath), dialogs, language, defaultListenPort)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupViewModel"/> class that sets up the active Workstation profile.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="configPath">The configuration of the active profile, created or updated by the setup.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="language">The language selector shown in the corner of the setup, or <see langword="null"/>.</param>
    /// <param name="defaultListenPort">The port of the local service offered to a new node.</param>
    public SetupViewModel(ILocalizer localizer, IActiveConfigPath configPath, IDialogService dialogs, LanguageViewModel? language = null, int defaultListenPort = DEFAULT_LISTEN_PORT)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        EndpointModes = EndpointModeOption.CreateAll(localizer);
        SelectedEndpointMode = EndpointModes[0];
        _configPath = configPath ?? throw new ArgumentNullException(nameof(configPath));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        Language = language;
        _defaultListenPort = defaultListenPort is >= 1 and <= 65535 ? defaultListenPort : DEFAULT_LISTEN_PORT;
    }

    /// <summary>
    /// Raised after the configuration was written.
    /// </summary>
    public event EventHandler? Completed;

    /// <summary>Gets the configuration file: the one of the active profile.</summary>
    public string ConfigPath => _configPath.ConfigPath;

    /// <summary>Gets the language selector, or <see langword="null"/> when the setup is shown without one.</summary>
    public LanguageViewModel? Language { get; }

    /// <summary>Gets a value indicating whether the language selector is shown.</summary>
    public bool HasLanguage => Language is not null;

    /// <summary>Gets the selectable roles.</summary>
    public IReadOnlyList<NodeRole> Roles { get; } = new[] { NodeRole.Workstation, NodeRole.Relay, NodeRole.Origin };

    /// <summary>Gets the label of the path field.</summary>
    public string PathLabel => DisplayText.PathLabel(_localizer, SelectedRole);

    /// <summary>Gets a value indicating whether the path applies to the role.</summary>
    public bool IsPathVisible => SelectedRole != NodeRole.Relay;

    /// <summary>Gets a value indicating whether the link token applies to the role.</summary>
    public bool IsTokenVisible => SelectedRole != NodeRole.Relay;

    /// <summary>Gets the connection modes offered.</summary>
    public IReadOnlyList<EndpointModeOption> EndpointModes { get; }

    /// <summary>Gets a value indicating whether the connection mode can be chosen: a Relay always uses its SSH server.</summary>
    public bool IsEndpointModeVisible => SelectedRole != NodeRole.Relay;

    /// <summary>Gets a value indicating whether the port of the direct endpoint is shown.</summary>
    public bool IsEndpointPortVisible => IsEndpointModeVisible && SelectedEndpointMode.Value == EndpointMode.Direct;

    /// <summary>Gets the connection mode that is saved: a Relay always uses its SSH server.</summary>
    private EndpointMode EffectiveEndpointMode => IsEndpointModeVisible ? SelectedEndpointMode.Value : EndpointMode.SshTunnel;

    /// <summary>Gets the explanation of the selected connection mode.</summary>
    public string EndpointHint => SelectedEndpointMode.Hint;

    /// <summary>Gets a value indicating whether a problem is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(Error);

    /// <summary>Gets a value indicating whether a notice is shown.</summary>
    public bool HasNotice => !string.IsNullOrEmpty(Notice);

    /// <summary>Gets the description of the selected role.</summary>
    public string RoleHint => _localizer.Get($"Setup.RoleHint.{SelectedRole}");

    /// <summary>
    /// Tells the bindings that the texts computed from the language changed.
    /// </summary>
    public void RefreshTexts() => OnPropertyChanged(string.Empty);

    /// <summary>
    /// Creates a valid node identifier from a machine name.
    /// </summary>
    /// <param name="machineName">The machine name.</param>
    /// <returns>The identifier.</returns>
    public static string DefaultNodeId(string? machineName)
    {
        var builder = new StringBuilder();
        foreach (var c in (machineName ?? string.Empty).Trim().ToLowerInvariant())
        {
            builder.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '-');
        }

        var id = builder.ToString().Trim('-', '.', '_');
        if (id.Length > 64)
        {
            id = id[..64];
        }

        return id.Length == 0 ? "node" : id;
    }

    /// <summary>
    /// Creates a random link token.
    /// </summary>
    /// <returns>The token.</returns>
    public static string CreateToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// Sets up a Workstation profile: a further profile offers a node identifier of its own, so two profiles never
    /// introduce themselves to one Origin as the same node, and keeps the role at Workstation.
    /// </summary>
    /// <param name="nodeIdSuffix">The identifier of the profile appended to the offered node identifier, or <see langword="null"/>.</param>
    /// <param name="roleLocked">Whether the role is fixed to Workstation.</param>
    public void UseProfile(string? nodeIdSuffix, bool roleLocked)
    {
        _nodeIdSuffix = string.IsNullOrWhiteSpace(nodeIdSuffix) ? null : nodeIdSuffix;
        IsRoleLocked = roleLocked;
    }

    /// <summary>
    /// Fills the form from an existing configuration or with defaults.
    /// </summary>
    /// <param name="existing">The existing options, or <see langword="null"/>.</param>
    /// <param name="error">The problem that opened the setup, or <see langword="null"/>.</param>
    public void Load(SyncBridgeOptions? existing, string? error)
    {
        var offeredNodeId = _nodeIdSuffix is null ? DefaultNodeId(Environment.MachineName) : DefaultNodeId(Environment.MachineName) + "-" + _nodeIdSuffix;
        if (existing is null)
        {
            NodeId = offeredNodeId;
            Name = Environment.MachineName;
            SelectedRole = NodeRole.Workstation;
            Path = string.Empty;
            ListenPort = _defaultListenPort;
            LinkToken = CreateToken();
            SelectedEndpointMode = EndpointModes[0];
            EndpointPort = 18444;
        }
        else
        {
            NodeId = string.IsNullOrWhiteSpace(existing.NodeId) ? offeredNodeId : existing.NodeId;
            Name = string.IsNullOrWhiteSpace(existing.Name) ? Environment.MachineName : existing.Name;
            SelectedRole = existing.Role;
            Path = RepositoryConfigurationEditor.ActivePath(existing) ?? string.Empty;
            ListenPort = existing.ListenPort is >= 1 and <= 65535 ? existing.ListenPort : 18443;
            LinkToken = existing.LinkToken ?? string.Empty;
            SelectedEndpointMode = EndpointModes.First(option => option.Value == existing.Endpoint.Mode);
            EndpointPort = existing.Endpoint.Port is >= 1 and <= 65535 ? existing.Endpoint.Port : 18444;
        }

        if (IsRoleLocked)
        {
            SelectedRole = NodeRole.Workstation;
        }

        Error = error;
        Notice = null;
    }

    /// <summary>
    /// Picks the path.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    [RelayCommand]
    private async Task BrowseAsync()
    {
        var folder = await _dialogs.PickFolderAsync(PathLabel);
        if (folder is not null)
        {
            Path = folder;
        }
    }

    /// <summary>
    /// Generates a new link token.
    /// </summary>
    [RelayCommand]
    private void GenerateToken() => LinkToken = CreateToken();

    /// <summary>
    /// Validates and writes the configuration.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!Core.Ids.NodeId.TryParse(NodeId.Trim(), out _))
        {
            Error = _localizer.Get("Setup.NodeIdInvalid");
            return;
        }

        if (IsPathVisible && string.IsNullOrWhiteSpace(Path))
        {
            Error = _localizer.Format("Setup.PathRequired", PathLabel.ToLower(_localizer.Culture));
            return;
        }

        IsBusy = true;
        try
        {
            var errors = await LocalConfigFile.SaveAsync(
                ConfigPath,
                new NodeSetupValues(NodeId, Name, SelectedRole, Path, (int)ListenPort, LinkToken, EffectiveEndpointMode, (int)EndpointPort),
                _localizer);
            if (errors.Count > 0)
            {
                Error = string.Join(Environment.NewLine, errors);
                return;
            }

            Error = null;
            Completed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = _localizer.Format("Setup.WriteFailed", ConfigPath, _localizer.Describe(ex));
        }
        finally
        {
            IsBusy = false;
        }
    }
}
