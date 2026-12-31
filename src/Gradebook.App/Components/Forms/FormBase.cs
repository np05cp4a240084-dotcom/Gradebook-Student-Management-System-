using Gradebook.App.Services;
using Gradebook.Core.Services;
using Microsoft.AspNetCore.Components;

namespace Gradebook.App.Components.Forms;

/// <summary>What every Add/Edit window shares: saving, errors and closing.</summary>
public abstract class FormBase : ComponentBase
{
    [Inject] protected Toaster Toaster { get; set; } = default!;

    [Parameter] public EventCallback OnSaved { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    protected bool Busy { get; private set; }
    protected UserException? Failure { get; set; }

    protected string? Error(string field) => Failure?.Errors.GetValueOrDefault(field);

    protected async Task SubmitAsync(Func<Task> save, string success)
    {
        if (Busy) return;
        Busy = true;
        Failure = null;
        try
        {
            await save();
            Toaster.Success(success);
            await OnSaved.InvokeAsync();
        }
        catch (UserException e)
        {
            Failure = e;
        }
        finally
        {
            Busy = false;
        }
    }
}
