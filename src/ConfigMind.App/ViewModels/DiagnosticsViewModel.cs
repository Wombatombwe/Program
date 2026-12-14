using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConfigMind.App.Navigation;
using ConfigMind.Application.Diagnostics;

namespace ConfigMind.App.ViewModels;

public sealed partial class DiagnosticsViewModel(IDiagnosticsService diagnostics) : PageViewModel
{
    public override string Title => "Диагностика";

    [ObservableProperty]
    public partial DiagnosticsSnapshot? Snapshot { get; private set; }

    public ObservableCollection<ErrorRecord> RecentErrors { get; } = [];

    public override void OnNavigatedTo() => Refresh();

    [RelayCommand]
    private void Refresh()
    {
        Snapshot = diagnostics.GetSnapshot();

        RecentErrors.Clear();
        foreach (var error in Snapshot.RecentErrors)
        {
            RecentErrors.Add(error);
        }
    }

    /// <summary>Lets a tester check the global error handling without a debugger.</summary>
    [RelayCommand]
    private static void RaiseTestError() =>
        throw new InvalidOperationException("Тестовая ошибка из панели диагностики.");
}
