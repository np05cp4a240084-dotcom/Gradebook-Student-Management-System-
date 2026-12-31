namespace Gradebook.Web.Services;

public class WebAppEnvironment(string databasePath) : IAppEnvironment
{
    public string DatabasePath { get; } = databasePath;

    // One object per visitor. The browser remembers the choice (see Routes.razor).
    public string Theme { get; set; } = "light";
}
