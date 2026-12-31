namespace Gradebook.App;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Mac Catalyst ignores Width and Height, so ask for a large minimum first
        // and relax it to 1024 once the window is open.
        var window = new Window(new MainPage())
        {
            Title = "Gradebook",
            Width = 1360,
            Height = 840,
            MinimumWidth = 1360,
            MinimumHeight = 840
        };
        window.Created += async (_, _) =>
        {
            await Task.Delay(1000);
            window.MinimumWidth = 1024;
            window.MinimumHeight = 700;
        };
        return window;
    }
}
