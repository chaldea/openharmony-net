using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OpenHarmony.Hosting;
using OpenHarmony.NDK.Bindings.Native;
using OpenHarmony.NDK.Bindings.Native.Manual.Accessibility;
using OpenHarmony.Views;
using static OpenHarmony.NDK.Bindings.Native.Manual.Accessibility.AccessibilityNative;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_Accessibility_ActionType;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_AccessibilityFocusMoveDirection;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_AccessibilityFocusType;

namespace OpenHarmony.Accessibility;

internal static unsafe partial class AccessibilityBridge
{
    [LibraryImport("libopenharmony_framework.so", EntryPoint = "openharmony_surface_accessibility")]
    private static partial int Register(AccessibilityCallbacks* callbacks);

    [LibraryImport("libopenharmony_framework.so", EntryPoint = "openharmony_surface_accessibility_event")]
    private static partial void Send(ArkUI_AccessibilityEventType type, int id);

    // XComponent retains the table and provides no callback cookie. SurfaceApplication
    // supports a single live surface. Only the session changes during recreation.
    private static volatile AccessibilitySession? _current;
    private static readonly AccessibilityCallbacks* Callbacks = CreateCallbacks();

    private static AccessibilityCallbacks* CreateCallbacks()
    {
        var table = (AccessibilityCallbacks*)RuntimeHelpers.AllocateTypeAssociatedMemory(
            typeof(AccessibilityBridge), sizeof(AccessibilityCallbacks));
        *table = new AccessibilityCallbacks
        {
            ById = &ById, ByText = &ByText, Focused = &Focused, Next = &Next,
            Execute = &Execute, Clear = &Clear, Cursor = &Cursor
        };
        return table;
    }

    internal static void Attach(SurfaceView view, AccessibilityNodeProvider provider)
    {
        _current = new AccessibilitySession(provider, view.Dispatcher, Send);
        try
        {
            int result = Register(Callbacks);
            if (result == 0) return;
            SurfaceApplication.Log($"ArkUI accessibility registration failed ({result})");
        }
        catch (EntryPointNotFoundException)
        {
            SurfaceApplication.Log("Update the Framework native host to enable accessibility.");
        }
        Detach();
    }

    internal static void Detach() => Interlocked.Exchange(ref _current, null)?.Dispose();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ById(long id, ArkUI_AccessibilitySearchMode mode, int request, nint list) =>
        Query(id, mode, 0, list);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ByText(long id, nint text, int request, nint list) =>
        text == 0 ? -1 : Query(id, 0, text, list);

    private static int Query(long id, ArkUI_AccessibilitySearchMode mode, nint text, nint list)
    {
        try
        {
            var session = _current;
            if (list == 0 || session?.Snapshot is not { } tree) return -1;
            var focus = session.FocusedId;
            int count = 0;
            foreach (var node in tree.Search(id, mode, Marshal.PtrToStringUTF8(text)))
            {
                if (Fill(OH_ArkUI_AddAndGetAccessibilityElementInfo(list), tree, node, focus) != 0) return -1;
                count++;
            }
            return count > 0 ? 0 : -1;
        }
        catch (Exception e) { return Failed(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Focused(long id, ArkUI_AccessibilityFocusType type, int request, nint info)
    {
        try
        {
            var session = _current;
            if (session?.Snapshot is not { } tree ||
                type is not (ARKUI_ACCESSIBILITY_NATIVE_FOCUS_TYPE_INPUT or ARKUI_ACCESSIBILITY_NATIVE_FOCUS_TYPE_ACCESSIBILITY))
                return -1;
            var focus = session.FocusedId;
            return Fill(info, tree, tree.Focused(id, type == ARKUI_ACCESSIBILITY_NATIVE_FOCUS_TYPE_INPUT, focus), focus);
        }
        catch (Exception e) { return Failed(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Next(long id, ArkUI_AccessibilityFocusMoveDirection direction, int request, nint info)
    {
        try
        {
            var session = _current;
            if (session?.Snapshot is not { } tree) return -1;
            bool reverse = direction is ARKUI_ACCESSIBILITY_NATIVE_DIRECTION_UP or
                ARKUI_ACCESSIBILITY_NATIVE_DIRECTION_LEFT or ARKUI_ACCESSIBILITY_NATIVE_DIRECTION_BACKWARD;
            return Fill(info, tree, tree.Next(id, reverse), session.FocusedId);
        }
        catch (Exception e) { return Failed(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Execute(long id, ArkUI_Accessibility_ActionType action, nint arguments, int request)
    {
        try { return _current?.Execute(id, action) == true ? 0 : -1; }
        catch (Exception e) { return Failed(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Clear()
    {
        try { return _current?.ClearFocus() == true ? 0 : -1; }
        catch (Exception e) { return Failed(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Cursor(long id, int request, int* index)
    {
        try
        {
            if (index == null || _current?.Snapshot?.Find(id)?.CursorPosition is not int position) return -1;
            *index = position;
            return 0;
        }
        catch (Exception e) { return Failed(e); }
    }

    private static int Failed(Exception error)
    {
        SurfaceApplication.Log($"ArkUI accessibility: {error.Message}");
        return -1;
    }

    private static int Fill(nint info, AccessibilitySnapshot tree, AccessibilityNodeInfo? n, int focusedId)
    {
        if (info == 0 || n == null) return -1;
        var b = n.Bounds;
        var rect = new ScreenRect(b.Left, b.Top, b.Right, b.Bottom);
        bool clickable = n.Enabled && n.Clickable;
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetElementId(info, n.Id), "SetElementId");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetParentId(info, tree.ParentId(n)), "SetParentId");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetComponentType(info, n.ComponentType), "SetComponentType");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetContents(info, n.Password ? n.Name : n.Value ?? n.Name), "SetContents");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetAccessibilityText(info, n.Name), "SetAccessibilityText");
        if (n.Description != null)
            PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetAccessibilityDescription(info, n.Description), "SetAccessibilityDescription");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetScreenRect(info, &rect), "SetScreenRect");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetVisible(info, true), "SetVisible");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetEnabled(info, n.Enabled), "SetEnabled");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetClickable(info, clickable), "SetClickable");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetFocusable(info, n.Focusable), "SetFocusable");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetFocused(info, n.Focused), "SetFocused");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetCheckable(info, n.Checkable), "SetCheckable");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetChecked(info, n.Checked), "SetChecked");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetSelected(info, n.Selected), "SetSelected");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetIsPassword(info, n.Password), "SetIsPassword");
        PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetAccessibilityFocused(info, n.Id == focusedId), "SetAccessibilityFocused");
        if (n.Children.Count > 0)
        {
            var ids = n.Children.Select(c => (long)c.Id).ToArray();
            fixed (long* children = ids)
                PlatformException.Check(OH_ArkUI_AccessibilityElementInfoSetChildNodeIds(info, ids.Length, children), "SetChildNodeIds");
        }
        NativeAction* actions = stackalloc NativeAction[2];
        fixed (byte* focus = "focus"u8, click = "click"u8)
        {
            actions[0] = new(n.Id == focusedId ? ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLEAR_ACCESSIBILITY_FOCUS
                : ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_GAIN_ACCESSIBILITY_FOCUS, (nint)focus);
            actions[1] = new(ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLICK, (nint)click);
            return OH_ArkUI_AccessibilityElementInfoSetOperationActions(info, clickable ? 2 : 1, actions);
        }
    }
}
