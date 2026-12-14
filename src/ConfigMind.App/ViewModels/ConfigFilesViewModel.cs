using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConfigMind.App.Navigation;
using ConfigMind.App.Services;
using ConfigMind.Application.Configuration;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Configuration;
using ConfigMind.Domain.Games;

namespace ConfigMind.App.ViewModels;

public sealed partial class ConfigFilesViewModel(
    IGameLibraryService library,
    IConfigurationDiscoveryService discovery,
    IFolderPicker folderPicker) : PageViewModel
{
    private IReadOnlyList<DiscoveredConfigFile> _allFiles = [];
    private bool _reloadingGames;

    public override string Title => "Конфиги";

    public ObservableCollection<GameLibraryEntry> Games { get; } = [];

    public ObservableCollection<ConfigFileRow> Files { get; } = [];

    public ObservableCollection<ScanLocation> Locations { get; } = [];

    public ObservableCollection<string> ExtraFolders { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    public partial GameLibraryEntry? SelectedGame { get; set; }

    [ObservableProperty]
    public partial bool ShowLowConfidence { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Выберите игру и нажмите «Найти конфиги».";

    [ObservableProperty]
    public partial string StatisticsText { get; private set; } = string.Empty;

    public override void OnNavigatedTo() => LoadGamesCommand.Execute(null);

    [RelayCommand]
    private async Task LoadGamesAsync()
    {
        var entries = await library.GetLibraryAsync(CancellationToken.None);

        // Read the selection after the await: the user may have picked a game while the library loaded.
        var selectedId = SelectedGame?.Id;

        // Clearing the list makes the bound ComboBox push a null selection; that must not wipe the results
        // of the game that is about to be selected again.
        _reloadingGames = true;
        try
        {
            Games.Clear();
            foreach (var entry in entries)
            {
                Games.Add(entry);
            }

            SelectedGame = Games.FirstOrDefault(g => g.Id == selectedId) ?? Games.FirstOrDefault();
        }
        finally
        {
            _reloadingGames = false;
        }

        if (SelectedGame?.Id != selectedId)
        {
            ClearResults("Выберите игру и нажмите «Найти конфиги».");
        }
    }

    partial void OnSelectedGameChanged(GameLibraryEntry? oldValue, GameLibraryEntry? newValue)
    {
        // Reloading the library creates new entry objects for the same games: keep the results then.
        if (_reloadingGames || (oldValue is not null && newValue is not null && oldValue.Id == newValue.Id))
        {
            return;
        }

        ClearResults("Выберите игру и нажмите «Найти конфиги».");
    }

    private void ClearResults(string status)
    {
        _allFiles = [];
        Files.Clear();
        StatisticsText = string.Empty;
        StatusText = status;
        ShowPlannedLocations();
    }

    partial void OnShowLowConfidenceChanged(bool value) => ApplyFilter();

    private bool CanScan() => SelectedGame is not null;

    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(CanScan))]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        var selected = SelectedGame!;
        var game = selected.Installation;
        var options = Options();
        StatusText = "Ищем файлы настроек…";
        var progress = new Progress<ConfigScanProgress>(p =>
            StatusText = $"Просмотрено: {p.EntriesVisited:N0}. Найдено кандидатов: {p.CandidatesFound}.");

        try
        {
            var result = await discovery.DiscoverAsync(game, options, progress, cancellationToken);
            if (SelectedGame?.Id != selected.Id || !options.AdditionalRoots.SequenceEqual(ExtraFolders))
            {
                // The user picked another game or changed the folders while scanning: drop the stale result.
                StatusText = "Игра или папки изменились во время поиска. Нажмите «Найти конфиги» ещё раз.";
                return;
            }

            _allFiles = result.Files;
            ShowLocations(result.Locations);
            ApplyFilter();

            var stats = result.Statistics;
            var high = result.Files.Count(f => f.Confidence == DiscoveryConfidence.High);
            var medium = result.Files.Count(f => f.Confidence == DiscoveryConfidence.Medium);
            var low = result.Files.Count - high - medium;
            StatusText = $"Найдено: высокая уверенность {high}, средняя {medium}, низкая {low}."
                + (stats.LimitReached is null ? string.Empty : " " + stats.LimitReached);
            StatisticsText = string.Create(CultureInfo.CurrentCulture,
                $"Папок: {stats.DirectoriesVisited:N0}, записей: {stats.EntriesVisited:N0}. Пропущено: недоступных папок {stats.InaccessibleDirectories}, прочитанных не полностью {stats.PartiallyReadDirectories}, ссылок и точек повторной обработки {stats.ReparsePointsSkipped}, служебных папок {stats.ExcludedDirectories}, больших файлов {stats.LargeFilesSkipped}, нечитаемых файлов {stats.UnreadableFiles}.");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Поиск отменён.";
        }
        catch (Exception ex)
        {
            // Leave a clear status; the global handler logs the error and tells the user.
            StatusText = $"Поиск не удался: {ex.Message}";
            throw;
        }
    }

    [RelayCommand]
    private void AddFolder()
    {
        var folder = folderPicker.PickFolder("Выберите дополнительную папку для поиска конфигов");
        if (folder is not null && !ExtraFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
        {
            ExtraFolders.Add(folder);
            ClearResults(FoldersChangedStatus);
        }
    }

    [RelayCommand]
    private void RemoveFolder(string? folder)
    {
        if (folder is not null && ExtraFolders.Remove(folder))
        {
            ClearResults(FoldersChangedStatus);
        }
    }

    private const string FoldersChangedStatus = "Список папок изменился. Нажмите «Найти конфиги», чтобы обновить результат.";

    private ConfigScanOptions Options() => new() { AdditionalRoots = [.. ExtraFolders] };

    private void ShowPlannedLocations()
    {
        if (SelectedGame is null)
        {
            Locations.Clear();
            return;
        }

        ShowLocations(discovery.PlanLocations(SelectedGame.Installation, Options()));
    }

    private void ShowLocations(IReadOnlyList<ScanLocation> locations)
    {
        Locations.Clear();
        foreach (var location in locations)
        {
            Locations.Add(location);
        }
    }

    private void ApplyFilter()
    {
        Files.Clear();
        foreach (var file in _allFiles)
        {
            if (ShowLowConfidence || file.Confidence != DiscoveryConfidence.Low)
            {
                Files.Add(new ConfigFileRow(file));
            }
        }
    }
}

/// <summary>Display wrapper for a discovered file.</summary>
public sealed class ConfigFileRow(DiscoveredConfigFile file)
{
    public DiscoveredConfigFile File { get; } = file;

    public string Path => File.Path;

    public string RelativePath => File.RelativePath;

    public string ConfidenceText => File.Confidence switch
    {
        DiscoveryConfidence.High => "Высокая",
        DiscoveryConfidence.Medium => "Средняя",
        _ => "Низкая, проверьте",
    };

    public DiscoveryConfidence Confidence => File.Confidence;

    public string Details => string.Create(CultureInfo.CurrentCulture,
        $"{FormatName(File.Format)} · {FormatSize(File.SizeBytes)} · изменён {File.LastModified.ToLocalTime():g} · {File.Location.Reason}");

    public string Reasons => string.Join(" · ", File.Reasons);

    private static string FormatName(ConfigFormat format) => format switch
    {
        ConfigFormat.KeyValueText => "ключ=значение",
        ConfigFormat.Binary => "двоичный",
        _ => format.ToString().ToUpperInvariant(),
    };

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024.0:0.#} КБ"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.#} МБ"),
    };
}
