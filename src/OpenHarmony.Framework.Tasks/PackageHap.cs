using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;

namespace OpenHarmony.Framework.Tasks;

public sealed class PackageHap : HapTask
{
    [Required] public string StageTemplate { get; set; } = "";
    [Required] public string BuildMode { get; set; } = "";

    public string PasteboardReason { get; set; } = "";
    public string LocationReason { get; set; } = "";

    protected override void ExecuteHap()
    {
        string stage = Path.Combine(WorkDirectory, "Stage");
        string template = FullPath(StageTemplate);
        RequireFile(Path.Combine(PublishDirectory, AssemblyName + ".so"), "NativeAOT output was not generated.");
        foreach (string file in Directory.EnumerateFiles(template, "*", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(stage, Path.GetRelativePath(template, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            if (Path.GetExtension(file).Equals(".png", StringComparison.OrdinalIgnoreCase))
                File.Copy(file, destination, true);
            else
            {
                string text = File.ReadAllText(file).Replace("@BUNDLE_NAME@", BundleName)
                    .Replace("@ASSEMBLY_NAME@", AssemblyName).Replace("@ABI@", Abi);
                if (LocationReason.Length > 0 || PasteboardReason.Length > 0)
                    text = ConfigurePermissions(file, text);
                if (!File.Exists(destination) || File.ReadAllText(destination) != text)
                    File.WriteAllText(destination, text);
            }
        }
        string libs = Directory.CreateDirectory(Path.Combine(stage, "entry/libs", Abi)).FullName;
        foreach (string file in Directory.EnumerateFiles(PublishDirectory))
            if (Regex.IsMatch(Path.GetFileName(file), @"\.so(\.|$)"))
                File.Copy(file, Path.Combine(libs, Path.GetFileName(file)), true);

        RunLauncher("ohpm", stage, "install");
        RunLauncher("hvigorw", stage, "--mode", "module", "-p", "product=default", "-p", "module=entry@default",
            "-p", $"buildMode={BuildMode}", "assembleHap", "--no-daemon");
        string hap = Path.Combine(stage, "entry/build/default/outputs/default/entry-default-unsigned.hap");
        RequireFile(hap, "Hvigor did not generate a HAP.");
        Directory.CreateDirectory(Path.GetDirectoryName(HapPath)!);
        File.Copy(hap, HapPath, true);
        Log.LogMessage(MessageImportance.High, "OpenHarmony HAP: {0}", HapPath);
    }

    // Generated Stage manifests and string resources are strict JSON, even though the
    // build tool also supports JSON5. Only modify the entry module and its strings.
    private string ConfigurePermissions(string file, string text)
    {
        var path = file.Replace(Path.DirectorySeparatorChar, '/');
        var manifest = path.EndsWith("/entry/src/main/module.json5", StringComparison.Ordinal);
        if (!manifest && !path.EndsWith("/entry/src/main/resources/base/element/string.json", StringComparison.Ordinal))
            return text;

        var root = System.Text.Json.Nodes.JsonNode.Parse(text)!;
        void Add(string resource, string reason, params string[] permissions)
        {
            if (string.IsNullOrWhiteSpace(reason)) return;
            if (!manifest)
            {
                root["string"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject { ["name"] = resource, ["value"] = reason });
                return;
            }
            foreach (var name in permissions)
                root["module"]!["requestPermissions"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject
                {
                    ["name"] = "ohos.permission." + name,
                    ["reason"] = "$string:" + resource,
                    ["usedScene"] = new System.Text.Json.Nodes.JsonObject
                    {
                        ["abilities"] = new System.Text.Json.Nodes.JsonArray("EntryAbility"),
                        ["when"] = "inuse"
                    }
                });
        }
        Add("location_reason", LocationReason, "APPROXIMATELY_LOCATION", "LOCATION");
        Add("pasteboard_reason", PasteboardReason, "READ_PASTEBOARD");
        return root.ToJsonString();
    }

    private void RunLauncher(string name, string stage, params string[] arguments)
    {
        string launcher = Path.Combine(CommandLineTools, "bin", OperatingSystem.IsWindows() ? name + ".bat" : name);
        RequireFile(launcher, "Install the official HarmonyOS command-line tools.");
        var start = new ProcessStartInfo(launcher, arguments) { WorkingDirectory = stage };
        if (OperatingSystem.IsWindows())
        {
            // cmd runs the vendor's batch launchers. Keep the path out of the command
            // text and allow only literal arguments when passing through the batch file.
            if (arguments.Any(arg => !Regex.IsMatch(arg, @"\A[A-Za-z0-9_@=.-]+\z")))
                throw new ArgumentException($"Invalid Hvigor build mode '{BuildMode}'.");
            start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            {
                Arguments = "/d /v:off /s /c \"\"%OHOS_LAUNCHER%\" " + string.Join(' ', arguments) + "\"",
                WorkingDirectory = stage
            };
            start.Environment["OHOS_LAUNCHER"] = launcher;
        }
        RunTool(start);
    }
}
