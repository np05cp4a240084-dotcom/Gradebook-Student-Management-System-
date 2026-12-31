var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents();

var app = builder.Build();

app.UseAntiforgery();
app.MapRazorComponents<Gradebook.Web.Host>();

app.Run();
