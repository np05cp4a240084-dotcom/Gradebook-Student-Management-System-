using Gradebook.Core.Models;

namespace Gradebook.Core.Security;

/// <summary>Who is signed in. Lives in memory only, so closing the app signs out.</summary>
public class AppSession
{
    private int? _teacherId;

    public bool IsSignedIn => _teacherId is not null;
    public bool IsLocked { get; private set; }

    /// <summary>Null when signed out OR locked, so the data layer returns nothing.</summary>
    public int? TeacherId => IsLocked ? null : _teacherId;

    public int? SignedInTeacherId => _teacherId;
    public string FullName { get; private set; } = "";
    public string Username { get; private set; } = "";

    public string? RememberedUsername { get; set; }

    public string FirstName => FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    public event Action? Changed;

    internal void SignIn(Teacher teacher)
    {
        _teacherId = teacher.Id;
        FullName = teacher.FullName;
        Username = teacher.Username;
        IsLocked = false;
        Changed?.Invoke();
    }

    public void SignOut()
    {
        _teacherId = null;
        FullName = Username = "";
        IsLocked = false;
        Changed?.Invoke();
    }

    public void Lock()
    {
        if (!IsSignedIn) return;
        IsLocked = true;
        Changed?.Invoke();
    }
}
