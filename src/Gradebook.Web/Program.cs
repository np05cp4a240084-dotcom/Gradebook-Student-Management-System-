using Gradebook.Core;
using Gradebook.Core.Data;
using Gradebook.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Kept outside wwwroot, so it can never be downloaded.
var dataFolder = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataFolder);
var databasePath = Path.Combine(dataFolder, "gradebook.db");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddGradebookCore(databasePath, ServiceLifetime.Scoped);
builder.Services.AddScoped<IAppEnvironment>(_ => new WebAppEnvironment(databasePath));
builder.Services.AddScoped<Toaster>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<GradebookContextFactory>().Migrate();

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<Gradebook.Web.Host>().AddInteractiveServerRenderMode();

app.Run();
