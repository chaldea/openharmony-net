namespace OpenHarmony.Accessibility;

/// <summary>Bounds in physical pixels relative to the XComponent.</summary>
public readonly record struct AccessibilityBounds(int Left, int Top, int Right, int Bottom);

/// <summary>A virtual ArkUI element. Use stable positive IDs unique within this surface.
/// Do not mutate a published node or its children. Password values must be omitted.</summary>
public sealed record AccessibilityNodeInfo(int Id, string ComponentType, string Name, AccessibilityBounds Bounds)
{
    public IReadOnlyList<AccessibilityNodeInfo> Children { get; init; } = [];
    public string? Value { get; init; }
    public string? Description { get; init; }
    public bool Enabled { get; init; } = true;
    public bool Clickable { get; init; }
    public bool Focusable { get; init; }
    public bool Focused { get; init; }
    public bool Checkable { get; init; }
    public bool Checked { get; init; }
    public bool Selected { get; init; }
    public bool Password { get; init; }
    public int? CursorPosition { get; init; }
}

/// <summary>Supplies virtual children of a SurfaceView. The host owns registration, queries,
/// accessibility focus and event delivery for the lifetime of the surface.</summary>
public abstract class AccessibilityNodeProvider
{
    /// <summary>Called on demand, possibly on a system thread. Return a consistent snapshot
    /// or null for an empty surface. Do not wait for the UI dispatcher.</summary>
    public abstract AccessibilityNodeInfo? CreateRootNode();

    /// <summary>Called on the surface thread. Recheck the target before applying the action.</summary>
    public virtual void OnClick(int nodeId) { }

    /// <summary>Invalidate the cached snapshot and request a new system query. Thread safe.</summary>
    public void NotifyContentChanged() => ContentChanged?.Invoke();

    internal event Action? ContentChanged;
}
