namespace ConfigMind.App.Services;

/// <summary>Asks the user to choose a folder. Behind an interface so ViewModels do not open dialogs directly.</summary>
public interface IFolderPicker
{
    string? PickFolder(string title);
}
