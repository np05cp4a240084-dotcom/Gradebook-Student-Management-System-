namespace Gradebook.Core.Services;

/// <summary>An expected problem (bad input, duplicate ID) with a message that is safe to show.</summary>
public class UserException : Exception
{
    /// <summary>Messages keyed by field name, so the form can show each next to its input.</summary>
    public IReadOnlyDictionary<string, string> Errors { get; }

    public UserException(string message) : base(message) => Errors = new Dictionary<string, string>();

    public UserException(IReadOnlyDictionary<string, string> errors)
        : base(string.Join(" ", errors.Values)) => Errors = errors;

    public UserException(string field, string message)
        : this(new Dictionary<string, string> { [field] = message }) { }
}

/// <summary>Too many wrong tries.</summary>
public class AccountBlockedException(int seconds)
    : UserException($"Too many wrong tries. Try again in {seconds} seconds.")
{
    public int Seconds { get; } = seconds;
}
