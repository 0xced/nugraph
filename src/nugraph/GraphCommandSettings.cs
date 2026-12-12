using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Chisel;
using NuGet.Common;
using NuGet.Frameworks;
using NuGet.Packaging.Core;
using NuGet.Versioning;
using Spectre.Console;
using Spectre.Console.Cli;

namespace nugraph;

[Flags]
[SuppressMessage("ReSharper", "InconsistentNaming", Justification = "Better fit for command line options")]
public enum UrlAction
{
    // ReSharper disable once UnusedMember.Global -- can be used for the --url option
    none = 0,
    open = 1 << 0,
    print = 1 << 1,
}

[SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Global", Justification = "Required for Spectre.Console.Cli binding")]
[SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global", Justification = "Required for Spectre.Console.Cli binding")]
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Instantiated by Spectre.Console.Cli through reflection")]
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by Spectre.Console.Cli through reflection")]
internal sealed class GraphCommandSettings : CommandSettings
{
    public const string DefaultTitle = "Dependency graph of [SOURCE]";

    public const string DefaultIgnoredPackages = ".NET meta-packages";

    [CommandArgument(0, "[SOURCE]")]
    [Description("The source of the graph\n" +
                 "Can be either\n" +
                 "  * the name of a NuGet package, optionally with a specific version, e.g. [b]Newtonsoft.Json@13.0.4[/]\n" +
                 "  * a .NET project file (csproj/fsproj/vbproj)\n" +
                 "  * a directory containing a single .NET project\n")]
    public string? SourceInput { get; init; }

    public FileOrPackage? Source { get; private set; }

    [CommandOption("-f|--framework <FRAMEWORK>")]
    [Description("The target framework to consider when building the dependency graph\n" +
                 "See https://learn.microsoft.com/en-us/dotnet/standard/frameworks#supported-target-frameworks for the list of supported target frameworks")]
    public string? FrameworkInput { get; init; }

    public NuGetFramework? Framework { get; private set; }

    [CommandOption("-r|--runtime <RUNTIME_IDENTIFIER>")]
    [Description("The target runtime to consider when building the dependency graph\n" +
                 "See https://learn.microsoft.com/en-us/dotnet/core/rid-catalog#known-rids for the list of known runtime identifiers")]
    public string? RuntimeIdentifier { get; init; }

    [CommandOption("-o|--output <OUTPUT>")]
    [Description("The path to the dependency graph output file\n" +
                 "A Mermaid diagram is written if the file name ends with either [b].mmd[/] or [b].mermaid[/], otherwise a Graphviz diagram is written\n" +
                 "If not specified, the default web browser is used to render the dependency graph using an online service\n" +
                 "See also the [b]--format[/] and [b]--url[/] options")]
    public FileInfo? OutputFile { get; init; }

    [CommandOption("-m|--format <FORMAT>")]
    [Description("The format to use when the [b]--output[/] option is not specified\n" +
                 "Use [b]mmd[/] or [b]mermaid[/] for Mermaid Live Editor https://mermaid.live\n" +
                 "Use [b]dot[/], [b]gv[/] or [b]graphviz[/] for Edotor https://edotor.net\n" +
                 "See https://github.com/0xced/nugraph/#output for even more supported formats")]
    [DefaultValue("mermaid")]
    public string Format { get; init; } = "";

    [CommandOption("-y|--layout <LAYOUT>")]
    [Description("The layout to use for Mermaid graphs\n" +
                 "The best layouts for a dependency graph are [b]dagre[/] (curved edges) or [b]elk[/] (straight edges)\n" +
                 "See https://mermaid.js.org/config/layouts.html#supported-layouts for all supported layouts")]
    [DefaultValue("dagre")]
    public string Layout { get; init; } = "";

    public OnlineService Service { get; private set; }

    [CommandOption("-u|--url")]
    [Description("Defines what to do when the [b]--output[/] option is not specified\n" +
                 "Use [b]open[/] (the default) for rendering the dependency graph using an online service or [b]print[/] for printing the graph URL on the standard output without opening the browser\n" +
                 "Both options can be combined with a comma, i.e. [b]open,print[/] to both open the URL and print it")]
    [DefaultValue(UrlAction.open)]
    public UrlAction UrlAction { get; init; }

    [CommandOption("-d|--direction <GRAPH_DIRECTION>")]
    [Description($"The direction of the dependency graph, possible values are [b]{nameof(GraphDirection.LeftToRight)}[/] (recommended for large graphs) and [b]{nameof(GraphDirection.TopToBottom)}[/] (good for small graphs)")]
    [DefaultValue(GraphDirection.LeftToRight)]
    public GraphDirection GraphDirection { get; init; }

    [CommandOption("-t|--title <GRAPH_TITLE>")]
    [Description("The title of the dependency graph")]
    [DefaultValue(DefaultTitle)]
    public string Title { get; set; } = "";

    [CommandOption("-s|--include-version")]
    [Description("Include package versions in the dependency graph nodes, e.g. [b]Serilog@4.3.0[/] instead of [b]Serilog[/]")]
    [DefaultValue(false)]
    public bool GraphIncludeVersions { get; init; }

    [CommandOption("-i|--ignore <PACKAGE>")]
    [Description("Packages to ignore in the dependency graph, may be used multiple times and supports * wildcards, e.g. [b]--ignore \"System.*\"[/]\n" +
                 $"See https://github.com/0xced/nugraph#meta-packages for the exhaustive list of ignored [b]{DefaultIgnoredPackages}[/] by default")]
    [DefaultValue(new[]{ DefaultIgnoredPackages })]
    public string[] GraphIgnore { get; set; } = [];

    [CommandOption("-k|--no-links")]
    [Description("Remove clickable links from the the dependency graph\n" +
                 "Can be useful to reduce the size of the graph if it becomes too large and Mermaid Live Editor is returning \"Maximum text size in diagram exceeded\"\n" +
                 "Also useful when using the Graphviz Interactive Preview extension for Visual Studio Code and clicking on nodes to highlight a dependency path")]
    [DefaultValue(false)]
    public bool NoLinks { get; set; }

    [CommandOption("-l|--log <LEVEL>")]
    [Description($"The NuGet operations log level, possible values are [b]{nameof(LogLevel.Debug)}[/], [b]{nameof(LogLevel.Verbose)}[/], [b]{nameof(LogLevel.Information)}[/], [b]{nameof(LogLevel.Minimal)}[/], [b]{nameof(LogLevel.Warning)}[/] and [b]{nameof(LogLevel.Error)}[/]")]
#if DEBUG
    [DefaultValue(LogLevel.Debug)]
#else
    [DefaultValue(LogLevel.Warning)]
#endif
    public LogLevel LogLevel { get; init; }

    [CommandOption("--nuget-root <PATH>", IsHidden = true)]
    [Description("The NuGet root directory, can be used to completely isolate nugraph from default NuGet operations")]
    public string? NuGetRoot { get; init; }

    [CommandOption("--sdk <PATH>", IsHidden = true)]
    [Description("Path to the .NET SDK directory, e.g. [b]/usr/local/share/dotnet/sdk/8.0.410[/]")]
    public DirectoryInfo? Sdk { get; init; }

    [CommandOption("--include-ignored-packages", IsHidden = true)]
    [Description("Include ignored packages in the dependency graph, used for debugging")]
    [DefaultValue(false)]
    public bool GraphWriteIgnoredPackages { get; init; }

    [CommandOption("--diagnose", IsHidden = true)]
    [Description("Prints diagnostics information")]
    [DefaultValue(false)]
    public bool Diagnose { get; init; }

    public override ValidationResult Validate()
    {
        try
        {
            Source = GetSource();
        }
        catch (InvalidNuGetVersionException exception)
        {
            return ValidationResult.Error($"Version {exception.Version} for package {exception.PackageName} is not a valid NuGet version.");
        }

        Service = GetOnlineService(Format);
        if (!Enum.IsDefined(Service))
        {
            return ValidationResult.Error($"{Format} is not a supported format. Valid values are mmd, mermaid, dot, gv and graphviz.");
        }

        if (Sdk is { Exists: false })
        {
            return ValidationResult.Error($"The SDK directory ({Sdk}) must exist.");
        }

        if (FrameworkInput != null)
        {
            Framework = NuGetFramework.Parse(FrameworkInput);
            if (Framework.IsUnsupported)
            {
                return ValidationResult.Error($"The target framework \"{FrameworkInput}\" is not supported. " +
                                              $"See https://learn.microsoft.com/en-us/dotnet/standard/frameworks#supported-target-frameworks for the list of supported target frameworks");
            }
        }

        return base.Validate();
    }

    private static OnlineService GetOnlineService(string fmt)
    {
        if (fmt.StartsWith("mermaid", StringComparison.OrdinalIgnoreCase) || fmt.StartsWith("mmd", StringComparison.OrdinalIgnoreCase))
        {
            if (fmt.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return fmt.Contains("kroki", StringComparison.OrdinalIgnoreCase) ? OnlineService.MermaidKrokiSvg : OnlineService.MermaidInkSvg;
            }

            if (fmt.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                return fmt.Contains("kroki", StringComparison.OrdinalIgnoreCase) ? OnlineService.MermaidKrokiPng : OnlineService.MermaidInkPng;
            }

            if (fmt.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || fmt.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.MermaidInkJpg;
            }

            if (fmt.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.MermaidInkWebp;
            }

            if (fmt.EndsWith("-edit", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.MermaidLiveEdit;
            }

            return OnlineService.MermaidLiveView;
        }

        if (fmt.StartsWith("dot", StringComparison.OrdinalIgnoreCase) || fmt.StartsWith("gv", StringComparison.OrdinalIgnoreCase) || fmt.StartsWith("graphviz", StringComparison.OrdinalIgnoreCase))
        {
            if (fmt.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.GraphvizKrokiPng;
            }

            if (fmt.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.GraphvizKrokiSvg;
            }

            if (fmt.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || fmt.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.GraphvizKrokiJpg;
            }

            if (fmt.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                return OnlineService.GraphvizKrokiPdf;
            }

            return OnlineService.GraphvizEdotor;
        }

        return (OnlineService)(-1);
    }

    private FileOrPackage? GetSource()
    {
        if (SourceInput == null)
            return null;

        var file = new FileInfo(SourceInput);
        if (file.Exists)
        {
            return file;
        }

        var directory = new DirectoryInfo(SourceInput);
        if (directory.Exists)
        {
            return directory;
        }

        return GetPackageIdentity(SourceInput);
    }

    private static PackageIdentity GetPackageIdentity(string packageId)
    {
        var parts = packageId.Split('@');
        if (parts.Length == 2)
        {
            if (NuGetVersion.TryParse(parts[1], out var version))
            {
                return new PackageIdentity(parts[0], version);
            }

            throw new InvalidNuGetVersionException(packageName: parts[0], version: parts[1]);
        }

        return new PackageIdentity(packageId, version: null);
    }

    private sealed class InvalidNuGetVersionException(string packageName, string version) : Exception
    {
        public string PackageName { get; } = packageName;
        public string Version { get; } = version;
    }
}