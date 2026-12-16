using System.Runtime.InteropServices;

namespace OpenHarmony.NDK.Bindings.Native.Manual.Accessibility;

// native_interface_accessibility.h. Keep the legacy ArkUI declarations source-compatible.
// The SDK uses const char*, one-byte bool and pointers for arguments and cursor output.
public unsafe struct AccessibilityCallbacks
{
    public delegate* unmanaged[Cdecl]<long, ArkUI_AccessibilitySearchMode, int, nint, int> ById;
    public delegate* unmanaged[Cdecl]<long, nint, int, nint, int> ByText;
    public delegate* unmanaged[Cdecl]<long, ArkUI_AccessibilityFocusType, int, nint, int> Focused;
    public delegate* unmanaged[Cdecl]<long, ArkUI_AccessibilityFocusMoveDirection, int, nint, int> Next;
    public delegate* unmanaged[Cdecl]<long, ArkUI_Accessibility_ActionType, nint, int, int> Execute;
    public delegate* unmanaged[Cdecl]<int> Clear;
    public delegate* unmanaged[Cdecl]<long, int, int*, int> Cursor;
}

public static unsafe partial class AccessibilityNative
{
    public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom);
    public readonly record struct NativeAction(ArkUI_Accessibility_ActionType Type, nint Description);

    private const string Ark = "libace_ndk.z.so";
    [LibraryImport(Ark)]
    public static partial nint OH_ArkUI_AddAndGetAccessibilityElementInfo(nint list);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetElementId(nint info, int value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetParentId(nint info, int value);

    [LibraryImport(Ark, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetComponentType(nint info, string value);

    [LibraryImport(Ark, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetContents(nint info, string value);

    [LibraryImport(Ark, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetAccessibilityText(nint info, string value);

    [LibraryImport(Ark, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetAccessibilityDescription(nint info, string value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetScreenRect(nint info, ScreenRect* rect);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetChildNodeIds(nint info, int count, long* children);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetOperationActions(nint info, int count, NativeAction* actions);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetVisible(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetEnabled(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetClickable(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetFocusable(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetFocused(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetCheckable(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetChecked(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetSelected(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetIsPassword(nint info, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Ark)]
    public static partial int OH_ArkUI_AccessibilityElementInfoSetAccessibilityFocused(nint info, [MarshalAs(UnmanagedType.I1)] bool value);
}
