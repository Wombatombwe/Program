using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConfigMind.App.Navigation;
using ConfigMind.App.Services;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;

namespace ConfigMind.App.ViewModels;

public sealed partial class GamesViewModel(IGameLibraryService library, IFolderPicker folderPicker) : PageViewModel
{
    private bool _loaded;

    public override string Title => "Игры";

    public ObservableCollection<GameLibraryEntry> Games { get; } = [];

    public ObservableCollection<DiscoveryIssue> Issues { get; } = [];

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    public override void OnNavigatedTo()
    {
        if (!_loaded)
        {
            _loaded = true;

            // Through a command so a failure reaches the global error handler instead of being lost.
            LoadCommand.Execute(null);
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var saved = await library.GetLibraryAsync(CancellationToken.None);
        ShowLibrary(saved);

        if (saved.Count == 0 && ScanCommand.CanExecute(null))
        {
            // First run: nothing saved yet, so look for games straight away.
            await ScanCommand.ExecuteAsync(null);
        }
        else
        {
            StatusText = $"В библиотеке игр: {saved.Count}.";
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        StatusText = "Ищем установленные игры…";

        try
        {
            var result = await library.RescanAsync(cancellationToken);
            ShowLibrary(result.Library);

            Issues.Clear();
            foreach (var issue in result.Issues)
            {
                Issues.Add(issue);
            }

            var counts = result.Counts;
            StatusText = $"В библиотеке игр: {result.Library.Count}. Новых: {counts.Added}, обновлено: {counts.Updated}, не найдено: {counts.MarkedMissing}."
                + (result.Issues.Count > 0 ? $" Предупреждений: {result.Issues.Count}." : string.Empty);
        }
        catch (OperationCanceledException)
        {
            StatusText = "Поиск отменён. Библиотека не изменилась.";
        }
    }

    [RelayCommand]
    private async Task AddManualAsync()
    {
        var folder = folderPicker.PickFolder("Выберите папку, в которую установлена игра");
        if (folder is null)
        {
            return;
        }

        var result = await library.AddManualAsync(folder, name: null, CancellationToken.None);
        StatusText = result.Status switch
        {
            ManualAddStatus.Added => $"Игра «{result.Entry!.Installation.Name}» добавлена.",
            ManualAddStatus.AlreadyInLibrary => $"Эта папка уже есть в библиотеке: «{result.Entry!.Installation.Name}».",
            ManualAddStatus.FolderNotFound => "Папка не найдена.",
            _ => "Этот путь нельзя добавить.",
        };

        if (result.Status == ManualAddStatus.Added)
        {
            ShowLibrary(await library.GetLibraryAsync(CancellationToken.None));
        }
    }

    [RelayCommand]
    private async Task RemoveAsync(GameLibraryEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        if (await library.RemoveAsync(entry.Id, CancellationToken.None))
        {
            Games.Remove(entry);
            StatusText = $"«{entry.Installation.Name}» убрана из библиотеки. Файлы игры не тронуты.";
        }
    }

    private void ShowLibrary(IReadOnlyList<GameLibraryEntry> entries)
    {
        Games.Clear();
        foreach (var entry in entries)
        {
            Games.Add(entry);
        }
    }
}
