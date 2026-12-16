using System.Globalization;
using OpenHarmony.Hosting;

namespace OpenHarmony;

/// <summary>System document selector. Returned paths refer to imported copies in the application's cache.</summary>
public sealed class DocumentViewPicker
{
    public Task<string[]> SelectAsync(bool multiple = false, params string[] suffixes) =>
        PlatformRequests.Send("select", [multiple ? "many" : "one", .. suffixes]);
}

public sealed record DeviceDetails(string Model, string Brand, string Version, bool IsEmulator);
public sealed record BundleDetails(string Name, string Version, string Build);
public sealed record LocationFix(long Timestamp, double Latitude, double Longitude, double Accuracy);
public enum NetworkBearer { None, Wifi, Cellular, Other }

/// <summary>Stage services bound to the current SurfaceView and UIAbilityContext.</summary>
public static class PlatformServices
{
    private static async Task<string> Value(string operation, params string[] arguments) =>
        (await PlatformRequests.Send(operation, arguments)).Single();

    public static async Task<BundleDetails> GetBundleAsync()
    {
        var a = await PlatformRequests.Send("bundle");
        return new(a[0], a[1], a[2]);
    }

    public static async Task<DeviceDetails> GetDeviceAsync()
    {
        var a = await PlatformRequests.Send("device");
        return new(a[0], a[1], a[2], a[3] == "true");
    }

    public static async Task<(string Files, string Cache, string Temp)> GetDirectoriesAsync()
    {
        var a = await PlatformRequests.Send("directories");
        return (a[0], a[1], a[2]);
    }
    public static event Action<bool, double, double, double>? MotionChanged;
    internal static void Motion(string[] data) =>
        MotionChanged?.Invoke(data[1] == "accel", double.Parse(data[2], CultureInfo.InvariantCulture),
            double.Parse(data[3], CultureInfo.InvariantCulture), double.Parse(data[4], CultureInfo.InvariantCulture));
    public static Task SetMotionEnabledAsync(bool acceleration, bool enabled) =>
        PlatformRequests.Send("motion", acceleration ? "accel" : "orientation", enabled ? "on" : "off");

    public static Task<string> GetLanguageAsync() => Value("language");
    public static async Task<(double Level, bool Charging)> GetBatteryAsync()
    {
        var a = await PlatformRequests.Send("battery");
        return (double.Parse(a[0], CultureInfo.InvariantCulture) / 100, a[1] == "true");
    }

    public static async Task<NetworkBearer> GetNetworkAsync() => Enum.Parse<NetworkBearer>(await Value("network"));
    public static Task OpenLinkAsync(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("https" or "http")) throw new ArgumentException("Expected an HTTP(S) link.");
        return PlatformRequests.Send("open", uri.AbsoluteUri);
    }
    public static Task SetTextAsync(string text) => PlatformRequests.Send("copy", text);
    public static Task<string> GetTextAsync() => Value("paste");
    public static Task ShowToastAsync(string message, int duration) => PlatformRequests.Send("toast", message, duration.ToString());
    public static Task VibrateAsync(int milliseconds) => PlatformRequests.Send("vibrate", milliseconds.ToString());
    public static Task SetKeyboardVisibleAsync(bool visible) => PlatformRequests.Send("keyboard", visible ? "show" : "hide");
    public static Task SetStatusBarVisibleAsync(bool visible) => PlatformRequests.Send("status", visible ? "show" : "hide");
    public static Task SetStatusBarColorAsync(string color, bool foreground) =>
        PlatformRequests.Send(foreground ? "foreground" : "background", color);
    public static async Task<bool> IsScreenReaderOpenAsync() => await Value("reader") == "true";
    public static Task AnnounceAsync(string text) => PlatformRequests.Send("announce", text);
    public static Task<string> CaptureAsync(bool video, bool front) =>
        Value("capture", video ? "video" : "photo", front ? "front" : "back");
    public static Task<string[]> SelectMediaAsync(string mime, int limit) => PlatformRequests.Send("gallery", mime, limit.ToString());
    public static async Task<bool> NotificationsEnabledAsync(bool request = false) =>
        await Value("notifications", request ? "request" : "check") == "true";
    public static Task PublishNotificationAsync(int id, string title, string text) =>
        PlatformRequests.Send("notify", id.ToString(), title, text);
    public static Task CancelNotificationAsync(int? id = null) => PlatformRequests.Send("cancel", id?.ToString() ?? "");
    public static async Task<(bool Precise, bool Approximate)> LocationAccessAsync(bool request = false)
    {
        var a = await PlatformRequests.Send("locationAccess", request ? "request" : "check");
        return (a[0] == "true", a[1] == "true");
    }
    public static async Task<LocationFix> GetLocationAsync(bool precise, int timeout)
    {
        var a = await PlatformRequests.Send("location", precise ? "precise" : "fast", timeout.ToString());
        return new(long.Parse(a[0], CultureInfo.InvariantCulture), double.Parse(a[1], CultureInfo.InvariantCulture),
            double.Parse(a[2], CultureInfo.InvariantCulture), double.Parse(a[3], CultureInfo.InvariantCulture));
    }
}
