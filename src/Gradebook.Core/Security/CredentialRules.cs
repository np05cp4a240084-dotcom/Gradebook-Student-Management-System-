namespace Gradebook.Core.Security;

public static class CredentialRules
{
    public const int MaxLength = 128;

    /// <summary>Returns null when acceptable, otherwise the reason it is not.</summary>
    public static string? CheckPassword(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "Enter a password or PIN.";
        if (value.Length > MaxLength) return $"Use at most {MaxLength} characters.";

        if (value.All(char.IsAsciiDigit))
        {
            if (value.Length < 6) return "A PIN needs at least 6 digits.";
            return IsObviousPin(value) ? "That PIN is too easy to guess." : null;
        }

        return value.Length >= 8 && value.Any(char.IsLetter) && value.Any(char.IsDigit)
            ? null
            : "Use 8 or more characters with letters and numbers, or a PIN of 6 or more digits.";
    }

    private static bool IsObviousPin(string pin)
    {
        // 123456 or 654321 (also wrapping round, such as 7890123).
        var steps = pin.Zip(pin.Skip(1), (a, b) => (b - a + 10) % 10).Distinct().ToList();
        if (steps is [0] or [1] or [9]) return true;

        // A short block repeated: 121212, 123123.
        return Enumerable.Range(2, pin.Length / 2 - 1)
            .Any(size => pin.Length % size == 0 && pin == string.Concat(Enumerable.Repeat(pin[..size], pin.Length / size)));
    }

    /// <summary>0 (empty) to 3 (strong). Only used to colour the strength bar.</summary>
    public static int Strength(string? value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        if (CheckPassword(value) is not null) return 1;

        var kinds = new[]
        {
            value.Any(char.IsLower), value.Any(char.IsUpper), value.Any(char.IsDigit),
            value.Any(c => !char.IsLetterOrDigit(c))
        }.Count(x => x);
        return value.Length >= 12 && kinds >= 3 ? 3 : 2;
    }
}
