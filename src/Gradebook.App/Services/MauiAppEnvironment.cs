namespace Gradebook.App.Services;

public class MauiAppEnvironment(string databasePath) : IAppEnvironment
{
    public string DatabasePath { get; } = databasePath;

    public string Theme
    {
        get => Preferences.Default.Get("theme", "light");
        set => Preferences.Default.Set("theme", value);
    }
}
