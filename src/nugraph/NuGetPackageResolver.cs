using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Espresso3389.HttpStream;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Frameworks;
using NuGet.Packaging;
using NuGet.Packaging.Core;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;

namespace nugraph;

internal sealed class NuGetPackageResolver
{
    private readonly ISettings _settings;
    private readonly ILogger _logger;
    private readonly IReadOnlyList<PackageSource> _packageSources;
    private readonly SourceCacheContext _sourceCacheContext;

    public NuGetPackageResolver(ISettings settings, ILogger logger, IReadOnlyList<PackageSource> packageSources, SourceCacheContext sourceCacheContext)
    {
        _settings = settings;
        _logger = logger;
        _packageSources = packageSources;
        _sourceCacheContext = sourceCacheContext;
    }

    public async Task<(PackageIdentity Identity, IReadOnlyCollection<NuGetFramework> Frameworks)> ResolveAsync(PackageIdentity package, CancellationToken cancellationToken)
    {
        var packageSources = GetPackageSources(package);

        foreach (var sourceRepository in packageSources.Select(e => Repository.Factory.GetCoreV3(e)))
        {
            var packageInfo = await GetRemoteSourceDependencyInfoAsync(package, _sourceCacheContext, sourceRepository, cancellationToken);
            if (packageInfo != null)
            {
                // Don't use sourceRepository.GetResourceAsync<FindPackageByIdResource>(cancellationToken) then GetDependencyInfoAsync because it downloads the full nupkg
                // Using HttpStream (which does HTTP range requests) is much more efficient
                var packageUri = new Uri(packageInfo.ContentUri);
                _logger.LogDebug($"Retrieving supported frameworks for {packageUri}");
                var httpHandlerResource = await sourceRepository.GetResourceAsync<HttpHandlerResource>(cancellationToken);
                var messageHandler = httpHandlerResource?.MessageHandler;
                // Use the message handler of HttpHandlerResource so that authenticated feeds work
                if (messageHandler == null)
                {
                    _logger.LogWarning("NuGet's HttpHandlerResource message handler is not available, authenticated feeds might not work");
                }
                // Disable the CA2000 warning because "disposeHandler: messageHandler == null" takes care of disposing the SocketsHttpHandler
#pragma warning disable CA2000 // Call System.IDisposable.Dispose on object created by 'new SocketsHttpHandler()' before all references to it are out of scope
                using var httpClient = new HttpClient(messageHandler ?? new SocketsHttpHandler(), disposeHandler: messageHandler == null);
#pragma warning restore CA2000
                await using var packageStream = await HttpStream.CreateAsync(packageUri, new MemoryStream(), ownStream: true, cachePageSize: 32768, cached: null, httpClient, cancellationToken);
                using var reader = new PackageArchiveReader(packageStream, leaveStreamOpen: true);
                var supportedFrameworks = (await reader.GetSupportedFrameworksAsync(cancellationToken)).Where(e => e.IsSpecificFramework).ToHashSet();
                if (supportedFrameworks.Count == 0)
                {
                    // No supported frameworks found, fallback to the target framework of the dependency groups
                    // Happens for metapackages such as https://www.nuget.org/packages/OpenTelemetry.AutoInstrumentation/1.15.0#dependencies-body-tab
                    supportedFrameworks.AddRange(packageInfo.DependencyGroups.Select(e => e.TargetFramework));
                }
                _logger.LogDebug($"  => {(supportedFrameworks.Count == 0 ? "∅" : string.Join(", ", supportedFrameworks.Select(e => e.GetShortFolderName())))}");
                return (packageInfo.Identity, supportedFrameworks);
            }
        }

        throw new PackageNotFoundException(package, packageSources);
    }

    private IReadOnlyList<PackageSource> GetPackageSources(PackageIdentity package)
    {
        var packageSourceMapping = PackageSourceMapping.GetPackageSourceMapping(_settings);
        if (packageSourceMapping.IsEnabled)
        {
            var sourceNames = packageSourceMapping.GetConfiguredPackageSources(package.Id);
            return [.. _packageSources.Where(e => sourceNames.Contains(e.Name))];
        }

        return _packageSources;
    }

    private async Task<RemoteSourceDependencyInfo?> GetRemoteSourceDependencyInfoAsync(PackageIdentity package, SourceCacheContext sourceCacheContext, SourceRepository sourceRepository, CancellationToken cancellationToken)
    {
        if (sourceRepository.PackageSource.IsLocal)
        {
            _logger.LogDebug($"Skipping {sourceRepository.PackageSource}");
            return null;
        }

        _logger.LogDebug($"Retrieving DependencyInfoResource for {sourceRepository}");
        var dependencyInfoResource = await sourceRepository.GetResourceAsync<DependencyInfoResource>(cancellationToken) ?? throw new InvalidOperationException("NuGet DependencyInfoResource is unavailable");
        _logger.LogDebug($"Resolving {package.Id} with {dependencyInfoResource}");
        var packageInfos = await dependencyInfoResource.ResolvePackages(package.Id, sourceCacheContext, _logger, cancellationToken);

        if (package.HasVersion)
        {
            var versionMatch = packageInfos.FirstOrDefault(e => e.Identity.Version == package.Version);
            _logger.LogDebug($"  => {package.Id}{(versionMatch != null ? $"/{versionMatch.Identity.Version} found" : $"/{package.Version} not found")}");
            return versionMatch;
        }

        RemoteSourceDependencyInfo? release = null;
        RemoteSourceDependencyInfo? preRelease = null;
        foreach (var packageInfo in packageInfos.Where(p => p.Listed))
        {
            switch (packageInfo.Identity.Version.IsPrerelease)
            {
                case true when preRelease == null || packageInfo.Identity.Version > preRelease.Identity.Version:
                    preRelease = packageInfo;
                    break;
                case false when release == null || packageInfo.Identity.Version > release.Identity.Version:
                    release = packageInfo;
                    break;
            }
        }

        var latestVersion = release ?? preRelease;
        _logger.LogDebug($"  => {package.Id}{(latestVersion != null ? $"/{latestVersion.Identity.Version}" : " not found")}");
        return latestVersion;
    }
}