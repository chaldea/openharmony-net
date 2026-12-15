using OpenHarmony.NDK.Bindings.Native;
using OpenHarmony.Threading;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_Accessibility_ActionType;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_AccessibilityEventType;

namespace OpenHarmony.Accessibility;

/// <summary>One surface lifetime. Native queries can race UI changes and teardown.</summary>
internal sealed class AccessibilitySession : IDisposable
{
    private readonly AccessibilityNodeProvider _provider;
    private readonly PlatformDispatcher _dispatcher;
    private readonly Action<ArkUI_AccessibilityEventType, int> _send;
    private readonly object _gate = new();
    private volatile bool _disposed;
    private volatile int _focused;
    private AccessibilitySnapshot? _snapshot;
    private int _revision;

    internal AccessibilitySession(AccessibilityNodeProvider provider, PlatformDispatcher dispatcher,
        Action<ArkUI_AccessibilityEventType, int> send)
    {
        _provider = provider;
        _dispatcher = dispatcher;
        _send = send;
        provider.ContentChanged += Invalidate;
    }

    public void Dispose()
    {
        _dispatcher.VerifyAccess();
        lock (_gate)
        {
            _disposed = true;
            _provider.ContentChanged -= Invalidate;
            _snapshot = null;
        }
    }

    internal int FocusedId => _focused;

    internal AccessibilitySnapshot? Snapshot
    {
        get
        {
            lock (_gate)
            {
                if (_disposed) return null;
                if (Volatile.Read(ref _snapshot) is { } cached) return cached;
                var revision = Volatile.Read(ref _revision);
                var tree = new AccessibilitySnapshot(_provider.CreateRootNode());
                Volatile.Write(ref _snapshot, tree);
                if (revision != Volatile.Read(ref _revision)) _snapshot = null;
                else if (_focused != 0 && tree.Find(_focused) == null) _focused = 0;
                return tree;
            }
        }
    }

    private void Invalidate()
    {
        // May run under the application's tree lock while a query waits for that lock.
        // Never acquire _gate here, and never cache a snapshot invalidated during creation.
        Interlocked.Increment(ref _revision);
        Volatile.Write(ref _snapshot, null);
        Notify(ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_PAGE_CONTENT_UPDATE, -1);
    }

    private void Notify(ArkUI_AccessibilityEventType type, int id) => _dispatcher.Post(() =>
    {
        if (!_disposed) _send(type, id);
    });

    internal bool Execute(long id, ArkUI_Accessibility_ActionType action)
    {
        lock (_gate)
        {
            if (Snapshot?.Find(id) is not { } node) return false;
            switch (action)
            {
                case ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLICK when node.Enabled && node.Clickable:
                    _dispatcher.Post(() =>
                    {
                        if (Snapshot?.Find(node.Id) is { Enabled: true, Clickable: true }) _provider.OnClick(node.Id);
                    });
                    return true;
                case ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_GAIN_ACCESSIBILITY_FOCUS:
                    if (_focused == node.Id) return true;
                    ClearFocus();
                    _focused = node.Id;
                    Notify(ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_ACCESSIBILITY_FOCUSED, node.Id);
                    return true;
                case ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLEAR_ACCESSIBILITY_FOCUS when _focused == node.Id:
                    return ClearFocus();
                default: return false;
            }
        }
    }

    internal bool ClearFocus()
    {
        lock (_gate)
        {
            if (_disposed) return false;
            var old = _focused;
            _focused = 0;
            if (old != 0) Notify(ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_ACCESSIBILITY_FOCUS_CLEARED, old);
            return true;
        }
    }
}
