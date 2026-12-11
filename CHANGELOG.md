# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.9.0][0.9.0] - 2026-12-12

* Vulnerability warnings don't cause nugraph to fail anymore when projects define `TreatWarningsAsErrors` as `true`.
* nugraph now renders meta-packages with the _ghostwhite_ color. Meta-packages are NuGet packages with no contents/assets. They only participate in the build process. In this example, the `PicoXLSX` is a meta-package which only has dependencies on the NanoXLSX packages but no actual dll file at runtime.

```mermaid
graph LR

classDef root stroke-width:4px
classDef default fill:aquamarine,stroke:#009061,color:#333333
classDef meta fill:ghostwhite,stroke:#A1A1A6

NanoXLSX.Formatting --> NanoXLSX.Core
NanoXLSX.Writer --> NanoXLSX.Core
PicoXLSX{{PicoXLSX}} --> NanoXLSX.Core
PicoXLSX --> NanoXLSX.Formatting
PicoXLSX --> NanoXLSX.Writer

class NanoXLSX.Core default
class NanoXLSX.Formatting default
class NanoXLSX.Writer default
class PicoXLSX root
class PicoXLSX meta
```

By default, the following meta-packages are ignored in the dependency graph because they generate a lot of noise and are not useful for understanding the actual dependencies:
* Microsoft.NETCore.Platforms
* Microsoft.NETCore.Targets
* Microsoft.NETFramework.ReferenceAssemblies
* NETStandard.Library

To show them in the dependency graph, use this option: `--ignore ""` (i.e. an empty string).

## [0.8.0][0.8.0] - 2026-09-24

* Fixed a potential error with future versions of the .NET SDK. This error won't happen again whenever the internal NuGet packages of the .NET SDK are updated to a newer version.

  > The expression "[MSBuild]::GetTargetFrameworkVersion(net6.0)" cannot be evaluated. Could not load file or assembly 'NuGet.Frameworks, Version=7.9.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35'. The located assembly's manifest definition does not match the assembly reference.

  Technical details: the `nugraph` tool doesn't depend on the `Microsoft.Build` and `Microsoft.Build.Locator` packages anymore.
* Make sure that the console cursor is displayed again if `nugraph` is terminated by pressing Ctrl+C twice.
* When Ctrl+C is invoked twice and the `NUGRAPH_CORE_DUMP` environment variable is set to `true`, a core dump is captured. This might help understand where exactly `nugraph` was stuck and why Ctrl+C had to be invoked twice to force termination.
* A short option equivalent to `--no-links` has been added: `-k`. 
* A new `--layout` (or `-y`) option has been added for Mermaid graphs. See https://mermaid.js.org/config/layouts.html#supported-layouts for all supported layouts.
  * Example graph with the `dagre` layout (the default layout)
    ![OpenTelemetry.AutoInstrumentation with dagre layout](resources/OpenTelemetry.AutoInstrumentation-dagre.svg)
  * Example graph with the `elk` layout
    ![OpenTelemetry.AutoInstrumentation with elk layout](resources/OpenTelemetry.AutoInstrumentation-elk.svg)

## [0.7.0][0.7.0] - 2026-08-21

* Huge speed-up for a much faster `nugraph` experience.
* Added logs (at _debug_ and _verbose_ levels) during the internal `dotnet restore` phase.

## [0.6.0][0.6.0] - 2026-08-21

* Fixed graph generation for packages on authenticated NuGet feeds.
* Fixed a bug where `nugraph` could fail with `InvalidProjectFileException` if run from a directory containing a `Directory.Build.props` file.
* Improved target framework detection for metapackages.
* Improved error message when the specified framework (with the `-f|--framework` option) is not supported.
* Fixed this issue that has arisen with recent versions of the .NET SDK.
  > The expression "[MSBuild]::GetTargetFrameworkVersion(net6.0)" cannot be evaluated. Could not load file or assembly 'NuGet.Frameworks, Version=7.9.0.0, Culture=neutral,
  PublicKeyToken=31bf3856ad364e35'. The located assembly's manifest definition does not match the assembly reference.
* Use `@` instead of `/` for separating package name and version. 

Before:

```shell
nugraph Newtonsoft.Json/13.0.4
```

After:

```shell
nugraph Newtonsoft.Json@13.0.4
```

## [0.5.0][0.5.0] - 2025-06-27

* Links to nuget.org are now added only for packages which are actually available on the NuGet Gallery. Previously, a non-working link to nuget.org would be added for packages coming from private NuGet feeds.
* Packages which are unavailable on the NuGet Gallery are now rendered in beige (moccasin), unless the `--no-links` option is specified.

Before:

```mermaid
graph LR
classDef default fill:aquamarine,stroke:#009061,color:#333333
MyPrivatePackage --> Serilog
click MyPrivatePackage "https://www.nuget.org/packages/MyPrivatePackage/1.0.0" "MyPrivatePackage 1.0.0"
click Serilog "https://www.nuget.org/packages/Serilog/4.3.0" "Serilog 4.3.0"
```

After:

```mermaid
graph LR
classDef default fill:aquamarine,stroke:#009061,color:#333333
classDef private fill:moccasin,stroke:#AF8844
MyPrivatePackage --> Serilog
class MyPrivatePackage private
click Serilog "https://www.nuget.org/packages/Serilog/4.3.0" "Serilog 4.3.0"
```

## [0.4.0][0.4.0] - 2025-06-26

* Fixed an issue where a project reference (blue) could be wrongly identified as package reference (green)
* Removed the `--no-browser` option, replaced with the `-u|--url` option
* Logs and status are now written to stderr. Only actual content is written to stdout, i.e.
  * The graph URL when `--url print` is used
  * The output of the `--help` and `--version` options

## [0.3.0][0.3.0] - 2025-06-24

Initial release

[Unreleased]: https://github.com/0xced/nugraph/compare/0.9.0...HEAD
[0.9.0]: https://github.com/0xced/nugraph/compare/0.8.0...0.9.0
[0.8.0]: https://github.com/0xced/nugraph/compare/0.7.0...0.8.0
[0.7.0]: https://github.com/0xced/nugraph/compare/0.6.0...0.7.0
[0.6.0]: https://github.com/0xced/nugraph/compare/0.5.0...0.6.0
[0.5.0]: https://github.com/0xced/nugraph/compare/0.4.0...0.5.0
[0.4.0]: https://github.com/0xced/nugraph/compare/0.3.0...0.4.0
[0.3.0]: https://github.com/0xced/nugraph/compare/b581197c8849922788f3e79fd88b417a8ca18db6...0.3.0
