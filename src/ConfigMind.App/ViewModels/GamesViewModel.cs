using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConfigMind.App.Navigation;
using ConfigMind.Application.Games;
using ConfigMind.Domain.Games;

namespace ConfigMind.App.ViewModels;

public sealed partial class GamesViewModel(IGameDiscoveryService discovery) : PageViewModel
{
    private bool _scannedOnce;

    public override string Title => "Игры";

    public ObservableCollection<GameInstallation> Games { get; } = [];

    public ObservableCollection<DiscoveryIssue> Issues { get; } = [];

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Поиск ещё не запускался.";

    public override void OnNavigatedTo()
    {
        if (!_scannedOnce && ScanCommand.CanExecute(null))
        {
            ScanCommand.Execute(null);
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        _scannedOnce = true;
        StatusText = "Ищем установленные игры…";

        try
        {
            var result = await discovery.DiscoverAsync(cancellationToken);

            Games.Clear();
            foreach (var game in result.Games)
            {
                Games.Add(game);
            }

            Issues.Clear();
            foreach (var issue in result.Issues)
            {
                Issues.Add(issue);
            }

            StatusText = result.Issues.Count == 0
                ? $"Найдено игр: {result.Games.Count}."
                : $"Найдено игр: {result.Games.Count}. Предупреждений: {result.Issues.Count}.";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Поиск отменён. Показаны прежние результаты.";
        }
    }
}
