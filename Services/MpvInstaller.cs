using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HanumanInstitute.LibMpv;

namespace Tsukasa.Services;

internal static class MpvInstaller
{
    private const string Version = "0.42.0";
    private const string WindowsLibraryName = "libmpv-2.dll";
    public static bool CanDownload => OperatingSystem.IsWindows() &&
        RuntimeInformation.ProcessArchitecture is Architecture.X64 or Architecture.Arm64;

    public static string? GetInstalledVersion()
    {
        // A missing DLL must not initialize the wrapper before the first download.
        if (!CanLoadLibrary())
        {
            return null;
        }

        try
        {
            using var context = new MpvContext();
            return context.MpvVersion.Get();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException
                                      or BadImageFormatException or MpvException)
        {
            return null;
        }
    }

    private static bool CanLoadLibrary()
    {
        string libraryName;
        if (OperatingSystem.IsWindows())
        {
            libraryName = WindowsLibraryName;
        }
        else if (OperatingSystem.IsMacOS())
        {
            libraryName = "libmpv.dylib";
        }
        else
        {
            libraryName = "libmpv.so.2";
        }

        var libraryPath = Path.Combine(AppContext.BaseDirectory, libraryName);
        if (!NativeLibrary.TryLoad(libraryPath, out var handle) &&
            !NativeLibrary.TryLoad(libraryName, out handle))
        {
            return false;
        }

        try
        {
            return NativeLibrary.TryGetExport(handle, "mpv_client_api_version", out _);
        }
        finally
        {
            NativeLibrary.Free(handle);
        }
    }

    public static async Task<string> InstallAsync(HttpClient httpClient, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Install libmpv using your system package manager, then restart Tsukasa.");
        }

        string architecture;
        string expectedHash;
        switch (RuntimeInformation.ProcessArchitecture)
        {
            case Architecture.X64:
                architecture = "x86_64";
                expectedHash = "8e5f77430efc53ef175804ba6618527e3af0448a0dcabf04d3cc72659d1a6fce";
                break;
            case Architecture.Arm64:
                architecture = "aarch64";
                expectedHash = "e5092a8ec0878127fcac2c33d15c566c569bd9dcf13cee4829ae91a2770abbcb";
                break;
            default:
                throw new PlatformNotSupportedException("MPV download requires Windows x64 or Arm64.");
        }

        var archiveName = $"libmpv-v{Version}-{architecture}-w64-mingw32-lgpl.zip";
        var downloadUrl = $"https://github.com/mpv-player/mpv/releases/download/v{Version}/{archiveName}";
        // Stage beside the executable so the verified DLL can be moved into place
        // only after download and extraction have completed.
        var stagingDirectory = Path.Combine(AppContext.BaseDirectory, $"mpv-download-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        try
        {
            var archivePath = Path.Combine(stagingDirectory, archiveName);
            await DownloadArchiveAsync(httpClient, downloadUrl, archivePath, cancellationToken);
            await VerifyArchiveAsync(archivePath, expectedHash, cancellationToken);
            await Task.Run(() => InstallArchive(archivePath, stagingDirectory, cancellationToken), cancellationToken);

            return GetInstalledVersion()
                ?? throw new InvalidDataException("The downloaded MPV library could not be loaded.");
        }
        finally
        {
            Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    private static async Task DownloadArchiveAsync(HttpClient httpClient, string url, string archivePath, CancellationToken cancellationToken)
    {
        // ResponseHeadersRead ends HttpClient's timeout before the body is copied.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(timeout.Token);
        await using var destination = File.Create(archivePath);
        await source.CopyToAsync(destination, timeout.Token);
    }

    private static async Task VerifyArchiveAsync(string archivePath, string expectedHash, CancellationToken cancellationToken)
    {
        await using var archive = File.OpenRead(archivePath);
        var hash = await SHA256.HashDataAsync(archive, cancellationToken);
        if (!Convert.ToHexString(hash).Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The MPV download failed checksum verification. Please try again.");
        }
    }

    private static void InstallArchive(string archivePath, string stagingDirectory, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var library = archive.GetEntry(WindowsLibraryName)
            ?? throw new InvalidDataException("The MPV archive did not contain libmpv-2.dll.");
        var stagedLibraryPath = Path.Combine(stagingDirectory, WindowsLibraryName);
        library.ExtractToFile(stagedLibraryPath);

        var licenseDirectory = Path.Combine(AppContext.BaseDirectory, "licenses", "mpv");
        Directory.CreateDirectory(licenseDirectory);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase) ||
                entry.Name.StartsWith("COPYING", StringComparison.OrdinalIgnoreCase))
            {
                entry.ExtractToFile(Path.Combine(licenseDirectory, entry.Name), overwrite: true);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        File.Move(stagedLibraryPath, Path.Combine(AppContext.BaseDirectory, WindowsLibraryName), overwrite: true);
    }
}
