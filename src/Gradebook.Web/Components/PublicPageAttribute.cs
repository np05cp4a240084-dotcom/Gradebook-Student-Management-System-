namespace Gradebook.Web.Components;

/// <summary>Marks the only pages that may be shown without signing in.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class PublicPageAttribute : Attribute;
