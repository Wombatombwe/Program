using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ConfigMind.App.Navigation;

namespace ConfigMind.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly NavigationService _navigation;

    public MainViewModel(NavigationService navigation)
    {
        _navigation = navigation;

        NavigationItems =
        [
            new NavigationItem("Обзор", "\uE80F", typeof(DashboardViewModel)),
            new NavigationItem("Игры", "\uE7FC", typeof(GamesViewModel)),
            new NavigationItem("Конфиги", "\uE713", typeof(ConfigFilesViewModel)),
            new NavigationItem("Диагностика", "\uE90F", typeof(DiagnosticsViewModel)),
        ];

        SelectedItem = NavigationItems[0];
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    [ObservableProperty]
    public partial NavigationItem? SelectedItem { get; set; }

    [ObservableProperty]
    public partial PageViewModel? CurrentPage { get; private set; }

    partial void OnSelectedItemChanged(NavigationItem? value)
    {
        if (value is not null)
        {
            CurrentPage = _navigation.Create(value.PageType);
        }
    }
}
