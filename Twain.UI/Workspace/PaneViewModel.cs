using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using System.Threading.Tasks;
using Twain.Core.Workspaces.Panes;
using Twain.UI.Options;

namespace Twain.UI.ViewModels.Workspaces;

/// <summary>
/// Provides presentation state and commands for one pane in the active
/// workspace.
/// </summary>
public sealed partial class PaneViewModel : ObservableObject
{
    /// <summary>
    /// Initializes a workspace pane view model.
    /// </summary>
    /// <param name="definition">
    /// The pane definition represented by this view model.
    /// </param>
    /// <param name="state">
    /// The initial workspace state of the pane.
    /// </param>
    /// <param name="content">
    /// The content presented within the pane.
    /// </param>
    public PaneViewModel(
        PaneDefinition definition,
        PaneState state,
        object content)
    {
        Definition = definition;
        State = state;
        Content = content;
        _title = definition.Title;
        _isVisible = state.IsVisible;
    }

    /// <summary>
    /// Gets the pane definition.
    /// </summary>
    public PaneDefinition Definition { get; }

    /// <summary>
    /// Gets the initial persisted state of the pane.
    /// </summary>
    /// <remarks>
    /// The view model currently tracks visibility separately from this
    /// immutable initial state. Workspace persistence will synchronize
    /// presentation changes with a new pane state in a later implementation.
    /// </remarks>
    public PaneState State { get; }

    private Action? _historyAction;

    /// <summary>
    /// Gets or sets the action used to open article history.
    /// </summary>
    public Action? HistoryAction
    {
        get => _historyAction;
        set
        {
            if (SetProperty(ref _historyAction, value))
            {
                OnPropertyChanged(nameof(HasHistoryAction));
            }
        }
    }

    /// <summary>
    /// Gets whether the History action is available.
    /// </summary>
    public bool HasHistoryAction => HistoryAction is not null;

    /// <summary>
    /// Executes the article history action.
    /// </summary>
    [RelayCommand]
    private void OpenHistory()
    {
        HistoryAction?.Invoke();
    }

    /// <summary>
    /// Action used to open the current article
    /// in the wiki's editing interface.
    /// </summary>
    private Action? _editOnWikiAction;

    /// <summary>
    /// Gets or sets whether the current article
    /// is on the user's watchlist.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WatchlistToolTip))]
    private bool _isArticleWatched;

    /// <summary>
    /// Gets or sets whether watchlist status
    /// is available for the current article.
    /// </summary>
    [ObservableProperty]
    private bool _hasWatchlistStatus;

    /// <summary>
    /// Gets the tooltip describing the available watchlist action.
    /// </summary>
    public string WatchlistToolTip =>
        IsArticleWatched
            ? "Remove article from your watchlist"
            : "Add article to your watchlist";

    /// <summary>
    /// Gets or sets the action used to toggle the current article's
    /// watchlist status.
    /// </summary>
    public Func<Task>? ToggleWatchlistAction { get; set; }

    /// <summary>
    /// Toggles the current article's watchlist status.
    /// </summary>
    [RelayCommand]
    private async Task ToggleWatchlistAsync()
    {
        if (ToggleWatchlistAction is not null)
        {
            await ToggleWatchlistAction();
        }
    }

    public Action? EditOnWikiAction
    {
        get => _editOnWikiAction;
        set
        {
            if (SetProperty(ref _editOnWikiAction, value))
            {
                OnPropertyChanged(nameof(HasEditOnWikiAction));
            }
        }
    }

    /// <summary>
    /// Gets whether the Edit on Wiki action is available.
    /// </summary>
    public bool HasEditOnWikiAction =>
        EditOnWikiAction is not null;

    /// <summary>
    /// Opens the current article in the wiki's editor.
    /// </summary>
    [RelayCommand]
    private void EditOnWiki()
    {
        EditOnWikiAction?.Invoke();
    }


    /// <summary>
    /// Gets or sets the latest article revision timestamp
    /// displayed in the pane header.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastEditTimestamp))]
    private string _lastEditTimestamp = string.Empty;

    /// <summary>
    /// Gets whether the header has a revision timestamp to display.
    /// </summary>
    public bool HasLastEditTimestamp =>
        !string.IsNullOrWhiteSpace(LastEditTimestamp);

    /// <summary>
    /// Gets the content presented within the pane.
    /// </summary>
    /// <remarks>
    /// The content may initially be text and may later be replaced by a
    /// pane-specific view model rendered through an Avalonia data template.
    /// </remarks>
    public object Content { get; }

    /// <summary>
    /// Gets the stable pane identifier.
    /// </summary>
    public PaneId Id => Definition.Id;

    /// <summary>
    /// Gets or sets the user-facing pane title.
    /// </summary>
    [ObservableProperty]
    private string _title = string.Empty;

    /// <summary>
    /// Gets or sets the action invoked by the pane's optional header button.
    /// </summary>
    public Action? HeaderAction { get; set; }

    /// <summary>
    /// Gets or sets the tooltip displayed for the pane's header action.
    /// </summary>
    public string HeaderActionToolTip { get; set; } = "Editing settings";

    /// <summary>
    /// Gets or sets the icon displayed for the pane's header action.
    /// </summary>
    public PaneHeaderActionIcon HeaderActionIcon { get; set; } =
        PaneHeaderActionIcon.Settings;

    /// <summary>
    /// Gets whether the pane header should display a settings icon.
    /// </summary>
    public bool ShowSettingsHeaderIcon =>
        HeaderActionIcon == PaneHeaderActionIcon.Settings;

    /// <summary>
    /// Gets whether the pane header should display a filter icon.
    /// </summary>
    public bool ShowFilterHeaderIcon =>
        HeaderActionIcon == PaneHeaderActionIcon.Filter;

    /// <summary>
    /// Gets whether the pane has an available header action.
    /// </summary>
    public bool HasHeaderAction => HeaderAction is not null;

    /// <summary>
    /// Gets or sets the optional status text displayed in the pane header.
    /// </summary>
    /// <remarks>
    /// This can represent article counts, alerts, processing progress,
    /// or other pane-specific status information.
    /// </remarks>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHeaderStatus))]
    private string _headerStatusText = string.Empty;

    /// <summary>
    /// Gets whether the pane has status information to display.
    /// </summary>
    public bool HasHeaderStatus =>
        !string.IsNullOrWhiteSpace(HeaderStatusText);

    /// <summary>
    /// Gets the general role performed by the pane.
    /// </summary>
    public PaneKind Kind => Definition.Kind;

    /// <summary>
    /// Gets a value indicating whether the pane may be closed by the user.
    /// </summary>
    public bool CanClose =>
        Definition.Capabilities.HasFlag(
            PaneCapabilities.Closable);

    /// <summary>
    /// Gets or sets whether the pane is currently visible.
    /// </summary>
    [ObservableProperty]
    private bool _isVisible;

    /// <summary>
    /// Hides the pane when the pane definition permits it to be closed.
    /// </summary>
    [RelayCommand]
    private void Close()
    {
        if (CanClose)
        {
            IsVisible = false;
        }
    }

    /// <summary>
    /// Executes the optional pane header action.
    /// </summary>
    [RelayCommand]
    private void ExecuteHeaderAction()
    {
        HeaderAction?.Invoke();
    }
    private OptionsViewModel? _administrativeOptions;

    /// <summary>
    /// Gets or sets the administrative options associated with this pane.
    /// </summary>
    public OptionsViewModel? AdministrativeOptions
    {
        get => _administrativeOptions;
        set
        {
            if (ReferenceEquals(_administrativeOptions, value))
            {
                return;
            }

            if (_administrativeOptions is not null)
            {
                _administrativeOptions.PropertyChanged -=
                    AdministrativeOptions_PropertyChanged;
            }

            SetProperty(ref _administrativeOptions, value);

            if (_administrativeOptions is not null)
            {
                _administrativeOptions.PropertyChanged +=
                    AdministrativeOptions_PropertyChanged;
            }

            OnPropertyChanged(nameof(HasAdministrativeActions));

            NotifyAdministrativePermissionsChanged();
        }
    }

    /// <summary>
    /// Gets whether this pane supports administrative actions.
    /// </summary>
    public bool HasAdministrativeActions =>
        AdministrativeOptions is not null;

    /// <summary>
    /// Gets whether the current page can be deleted.
    /// </summary>
    public bool CanDeleteCurrentPage =>
        AdministrativeOptions?.CanDeleteCurrentPage == true;

    /// <summary>
    /// Gets whether the current page can be moved.
    /// </summary>
    public bool CanMoveCurrentPage =>
        AdministrativeOptions?.CanMoveCurrentPage == true;

    /// <summary>
    /// Gets whether the current page's protection can be managed.
    /// </summary>
    public bool CanProtectCurrentPage =>
        AdministrativeOptions?.CanProtectCurrentPage == true;

    /// <summary>
    /// Propagates administrative permission changes to the pane header.
    /// </summary>
    private void AdministrativeOptions_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(OptionsViewModel.CanDeleteCurrentPage):
                OnPropertyChanged(nameof(CanDeleteCurrentPage));
                break;

            case nameof(OptionsViewModel.CanMoveCurrentPage):
                OnPropertyChanged(nameof(CanMoveCurrentPage));
                break;

            case nameof(OptionsViewModel.CanProtectCurrentPage):
                OnPropertyChanged(nameof(CanProtectCurrentPage));
                break;

            case null:
            case "":
                NotifyAdministrativePermissionsChanged();
                break;
        }
    }

    /// <summary>
    /// Refreshes all administrative permission bindings.
    /// </summary>
    private void NotifyAdministrativePermissionsChanged()
    {
        OnPropertyChanged(nameof(CanDeleteCurrentPage));
        OnPropertyChanged(nameof(CanMoveCurrentPage));
        OnPropertyChanged(nameof(CanProtectCurrentPage));
    }

    public Action? DeletePageAction { get; set; }
    public Action? MovePageAction { get; set; }
    public Action? ProtectPageAction { get; set; }

    [RelayCommand]
    private void DeletePage() => DeletePageAction?.Invoke();

    [RelayCommand]
    private void MovePage() => MovePageAction?.Invoke();

    [RelayCommand]
    private void ProtectPage() => ProtectPageAction?.Invoke();
}

/// <summary>
/// Identifies the icon displayed by a workspace pane header action.
/// </summary>
public enum PaneHeaderActionIcon
{
    /// <summary>
    /// Displays a settings icon.
    /// </summary>
    Settings,

    /// <summary>
    /// Displays a filtering icon.
    /// </summary>
    Filter
}