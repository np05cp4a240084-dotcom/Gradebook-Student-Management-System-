namespace Gradebook.Web.Services;

/// <summary>The few things only the running device knows. Keeps the Razor files free of MAUI code.</summary>
public interface IAppEnvironment
{
    string DatabasePath { get; }

    /// <summary>"light" or "dark", remembered between runs.</summary>
    string Theme { get; set; }
}
