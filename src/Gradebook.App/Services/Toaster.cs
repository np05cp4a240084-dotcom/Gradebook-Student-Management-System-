namespace Gradebook.App.Services;

/// <summary>Small success messages. "Changed" also tells the top bar that data was saved.</summary>
public class Toaster
{
    public record Toast(Guid Id, string Message);

    public List<Toast> Items { get; } = [];
    public event Action? Changed;
    public event Action? DataSaved;

    /// <summary>Messages can name records, so they are removed when the app locks or signs out.</summary>
    public void Clear()
    {
        Items.Clear();
        Changed?.Invoke();
    }

    public void Success(string message)
    {
        var toast = new Toast(Guid.NewGuid(), message);
        Items.Add(toast);
        if (Items.Count > 3) Items.RemoveAt(0);
        Changed?.Invoke();
        DataSaved?.Invoke();
        _ = RemoveLaterAsync(toast);
    }

    private async Task RemoveLaterAsync(Toast toast)
    {
        await Task.Delay(3500);
        Items.Remove(toast);
        Changed?.Invoke();
    }
}
