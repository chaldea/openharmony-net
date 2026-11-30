using System.Text.Json;

namespace Chaldea.OpenHarmony.Workload;

// Register only the manifest. The selected Windows SDK owns MSI package
// acquisition, reference counts, installation records and uninstallation.
internal sealed class UserWorkload(SdkInstallation sdk, string version, string manifest, string targets)
{
    private const string ManifestRoots = "DOTNETSDK_WORKLOAD_MANIFEST_ROOTS";
    private const string PackRoots = "DOTNETSDK_WORKLOAD_PACK_ROOTS";
    private string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Chaldea", "OpenHarmony", "workloads", sdk.FeatureBand);
    private string Registration => Path.Combine(Home, "registered", version, "sdk-manifests");

    public int Execute(string command, List<string> options)
    {
        if (command is "list" or "update")
            return Program.RunInteractive(sdk.DotnetPath, ["workload", command, .. options]);
        Directory.CreateDirectory(Home);
        using var installLock = new FileStream(Path.Combine(Home, ".lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        // The current HarmonyOS MSI payloads are unsigned.
        if (command is ("install" or "uninstall") && !options.Any(arg => arg.Split('=', ':')[0] == "--skip-sign-check"))
            options.Insert(0, "--skip-sign-check");
        if (command == "uninstall")
            return Program.RunInteractive(sdk.DotnetPath, ["workload", "uninstall", "harmonyos", .. options]);
        if (command == "unregister")
        {
            string output = Program.Run(sdk.DotnetPath, ["workload", "list", "--machine-readable"]);
            using var state = JsonDocument.Parse(output);
            if (state.RootElement.GetProperty("installed").EnumerateArray().Any(id => id.GetString() == "harmonyos"))
                throw new InvalidOperationException("Run dotnet workload uninstall harmonyos before unregistering.");
            UpdateRoots(ManifestRoots, null);
            UpdateRoots(PackRoots, null);
            return 0;
        }

        string dir = Path.Combine(Registration, sdk.FeatureBand, ManifestRegistration.ManifestId, version);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "WorkloadManifest.targets"), targets);
        File.WriteAllText(Path.Combine(dir, "WorkloadManifest.json"), manifest);
        UpdateRoots(ManifestRoots, Registration);
        // Retire resolver overrides from preview.3 without touching files in use.
        UpdateRoots(PackRoots, null);
        Console.WriteLine($"Registered harmonyos {version} for SDK {sdk.Version}. Open a new terminal for direct dotnet commands.");
        if (command == "register") return 0;
        if (!options.Any(arg => arg.Split('=', ':')[0] is "--skip-manifest-update" or "--version" or "--from-rollback-file"))
            options.Insert(0, "--skip-manifest-update");
        return Program.RunInteractive(sdk.DotnetPath, ["workload", "install", "harmonyos", .. options]);
    }

    private void UpdateRoots(string variable, string? add)
    {
        foreach (var scope in new[] { EnvironmentVariableTarget.User, EnvironmentVariableTarget.Process })
        {
            string? oldValue = Environment.GetEnvironmentVariable(variable, scope);
            var roots = (oldValue ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => !Path.IsPathFullyQualified(path) ||
                    !Path.GetFullPath(path).StartsWith(Home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (add != null) roots.Insert(0, add);
            string? newValue = roots.Count == 0 ? null : string.Join(Path.PathSeparator, roots);
            if (oldValue != newValue) Environment.SetEnvironmentVariable(variable, newValue, scope);
        }
    }
}
