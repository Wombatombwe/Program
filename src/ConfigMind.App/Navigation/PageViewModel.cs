using CommunityToolkit.Mvvm.ComponentModel;

namespace ConfigMind.App.Navigation;

/// <summary>Base class for a screen shown in the main window's content area.</summary>
public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    /// <summary>Called each time the page becomes the current page.</summary>
    public virtual void OnNavigatedTo()
    {
    }
}
