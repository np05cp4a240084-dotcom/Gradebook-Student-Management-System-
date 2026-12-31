using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Gradebook.Core.Services;

/// <summary>Collects one message per field, then throws them all together.</summary>
internal partial class Validator
{
    private readonly Dictionary<string, string> _errors = [];

    public void Add(string field, string message) => _errors.TryAdd(field, message);

    public string Required(string field, string? value, string label, int max = 100)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0) Add(field, $"{label} is required.");
        else if (text.Length > max) Add(field, $"{label} can have at most {max} characters.");
        return text;
    }

    public string Optional(string field, string? value, string label, int max = 200)
    {
        var text = value?.Trim() ?? "";
        if (text.Length > max) Add(field, $"{label} can have at most {max} characters.");
        return text;
    }

    public string Email(string field, string? value)
    {
        var text = Required(field, value, "Email", 200);
        if (text.Length > 0 && !IsEmail(text)) Add(field, "Enter a valid email address.");
        return text;
    }

    public string Phone(string field, string? value)
    {
        var text = value?.Trim() ?? "";
        if (text.Length > 0 && (!PhoneCharacters().IsMatch(text) || text.Count(char.IsAsciiDigit) is < 7 or > 15))
            Add(field, "Enter a valid phone number (7 to 15 digits).");
        return text;
    }

    public void ThrowIfAny()
    {
        if (_errors.Count > 0) throw new UserException(_errors);
    }

    private static bool IsEmail(string text) =>
        MailAddress.TryCreate(text, out var address) && address.Address == text && address.Host.Contains('.');

    [GeneratedRegex(@"^\+?[0-9 ()\-]+$")]
    private static partial Regex PhoneCharacters();
}
