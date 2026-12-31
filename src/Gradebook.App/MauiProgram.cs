using Gradebook.App.Services;
using Gradebook.Core;
using Gradebook.Core.Data;
using Microsoft.Extensions.Logging;

namespace Gradebook.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        Directory.CreateDirectory(FileSystem.AppDataDirectory);
        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "gradebook.db");
        builder.Services.AddGradebookCore(databasePath);
        builder.Services.AddSingleton<IAppEnvironment>(new MauiAppEnvironment(databasePath));
        builder.Services.AddSingleton<Toaster>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        app.Services.GetRequiredService<GradebookContextFactory>().Migrate();
        return app;
    }
}
