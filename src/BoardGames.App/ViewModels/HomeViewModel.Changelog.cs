namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    /// <summary>Whether the list of what has changed on the site is open.</summary>
    public bool ShowWhatsNew { get; private set; }

    public void ToggleWhatsNew()
    {
        ShowWhatsNew = !ShowWhatsNew;
        NotifyStateChanged();
    }
}
