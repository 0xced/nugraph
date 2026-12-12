using System;
using System.Collections.Generic;
using NuGet.Configuration;
using NuGet.Packaging.Core;

namespace nugraph;

public class PackageNotFoundException(PackageIdentity package, IReadOnlyList<PackageSource> sources) : Exception($"Package {package} was not found.")
{
    public PackageIdentity Package { get; } = package;
    public IReadOnlyList<PackageSource> Sources { get; } = sources;
}