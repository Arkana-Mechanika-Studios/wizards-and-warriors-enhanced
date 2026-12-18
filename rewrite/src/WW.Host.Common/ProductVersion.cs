using System.Reflection;

namespace WW.Host.Common;

/// <summary>
/// The product's release version: the <c>Version</c> of rewrite/Directory.Build.props, which every assembly carries as its
/// <see cref="AssemblyInformationalVersionAttribute"/>. <c>--version</c> prints it; a screen that shows the version reads <see cref="Text"/>.
/// </summary>
// new: no original counterpart; the release's version
public static class ProductVersion
{
    /// <summary>The product's name as players see it.</summary>
    public static string Name { get; } = typeof(ProductVersion).Assembly.GetCustomAttribute<AssemblyProductAttribute>()!.Product;

    /// <summary>The version, such as "0.9.0" (no commit suffix: IncludeSourceRevisionInInformationalVersion is off).</summary>
    public static string Text { get; } =
        typeof(ProductVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    /// <summary>The commit the build was made from (the build's <c>WW_COMMIT</c>: CI sets it, a developer's build says "unknown"); a recording is played only by the build that made it.</summary>
    public static string Commit { get; } =
        typeof(ProductVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "Commit")?.Value is { Length: > 0 } commit ? commit : "unknown";

    /// <summary>The line <c>--version</c> prints: the name and the version.</summary>
    public static string Line => Name + " " + Text;
}
