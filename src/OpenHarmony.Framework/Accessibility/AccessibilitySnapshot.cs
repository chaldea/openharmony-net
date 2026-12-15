using static OpenHarmony.NDK.Bindings.Native.ArkUI_AccessibilitySearchMode;
using OpenHarmony.NDK.Bindings.Native;

namespace OpenHarmony.Accessibility;

internal sealed class AccessibilitySnapshot
{
    // AccessibilityElementInfo::ROOT_PARENT_ID attaches the subtree to the XComponent.
    // -1 is a root query, not the root's parent.
    private const int RootParentId = -2100000;
    private readonly Dictionary<int, (AccessibilityNodeInfo Node, int Parent)> _index = [];
    private readonly AccessibilityNodeInfo? _root;

    internal AccessibilitySnapshot(AccessibilityNodeInfo? root)
    {
        _root = root;
        if (root != null) Add(root, RootParentId);
    }

    private void Add(AccessibilityNodeInfo node, int parent)
    {
        if (node.Id <= 0 || !_index.TryAdd(node.Id, (node, parent)))
            throw new ArgumentException("Accessibility IDs must be positive and unique.", nameof(node));
        foreach (var child in node.Children) Add(child, node.Id);
    }

    internal int ParentId(AccessibilityNodeInfo node) => _index[node.Id].Parent;

    internal AccessibilityNodeInfo? Find(long id) => id switch
    {
        -1 or 0 => _root,
        > 0 and <= int.MaxValue => _index.GetValueOrDefault((int)id).Node,
        _ => null
    };

    private static IEnumerable<AccessibilityNodeInfo> Subtree(AccessibilityNodeInfo node)
    {
        yield return node;
        foreach (var child in node.Children)
            foreach (var item in Subtree(child)) yield return item;
    }

    internal IEnumerable<AccessibilityNodeInfo> Search(long id, ArkUI_AccessibilitySearchMode mode, string? text)
    {
        if (Find(id) is not { } node) yield break;
        if (text != null)
        {
            foreach (var item in Subtree(node))
                if (item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    (!item.Password && item.Value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true))
                    yield return item;
            yield break;
        }

        yield return node;
        var parent = Find(ParentId(node));
        if ((mode & ARKUI_ACCESSIBILITY_NATIVE_SEARCH_MODE_PREFETCH_PREDECESSORS) != 0)
            for (var p = parent; p != null; p = Find(ParentId(p))) yield return p;
        if ((mode & ARKUI_ACCESSIBILITY_NATIVE_SEARCH_MODE_PREFETCH_SIBLINGS) != 0 && parent != null)
            foreach (var sibling in parent.Children)
                if (sibling.Id != node.Id) yield return sibling;
        if ((mode & ARKUI_ACCESSIBILITY_NATIVE_SEARCH_MODE_PREFETCH_RECURSIVE_CHILDREN) != 0)
        {
            foreach (var item in Subtree(node).Skip(1)) yield return item;
        }
        else if ((mode & ARKUI_ACCESSIBILITY_NATIVE_SEARCH_MODE_PREFETCH_CHILDREN) != 0)
            foreach (var child in node.Children) yield return child;
    }

    internal AccessibilityNodeInfo? Focused(long id, bool input, int accessibilityFocus) =>
        Find(id) is { } root ? Subtree(root).FirstOrDefault(n => input ? n.Focused : n.Id == accessibilityFocus) : null;

    internal AccessibilityNodeInfo? Next(long id, bool reverse)
    {
        if (_root == null) return null;
        var nodes = Subtree(_root);
        if (reverse) nodes = nodes.Reverse();
        if (id is not (-1 or 0)) nodes = nodes.SkipWhile(n => n.Id != id).Skip(1);
        return nodes.FirstOrDefault(n => n.Focusable || n.Name.Length != 0);
    }
}
