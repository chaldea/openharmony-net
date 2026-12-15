using OpenHarmony.Accessibility;
using OpenHarmony.NDK.Bindings.Native;
using OpenHarmony.Threading;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_Accessibility_ActionType;
using static OpenHarmony.NDK.Bindings.Native.ArkUI_AccessibilityEventType;

namespace OpenHarmony.Framework.Tests;

public class AccessibilityTests
{
    private static readonly AccessibilityNodeInfo Root = new(1, "Column", "", default)
    {
        Children =
        [
            new(2, "Column", "Toolbar", default)
            {
                Children = [new(3, "Button", "Save", default) { Clickable = true }]
            },
            new(4, "TextInput", "Title", default) { Value = "Miko", Focused = true },
            new(5, "TextInput", "Password", default) { Value = "secret", Password = true },
            new(6, "Button", "Unavailable", default) { Enabled = false, Clickable = true }
        ]
    };

    private sealed class Provider : AccessibilityNodeProvider
    {
        public int Queries;
        public List<int> Clicks = [];
        public AccessibilityNodeInfo? RootNode = Root;
        public override AccessibilityNodeInfo? CreateRootNode() { Queries++; return RootNode; }
        public override void OnClick(int nodeId) => Clicks.Add(nodeId);
    }

    [Theory]
    [InlineData(-1, 0, "1")]
    [InlineData(-1, 8, "1,2,3,4,5,6")]
    [InlineData(1, 4, "1,2,4,5,6")]
    [InlineData(3, 1, "3,2,1")]
    [InlineData(2, 6, "2,4,5,6,3")]
    [InlineData(99, 8, "")]
    [InlineData(4294967299L, 0, "")]
    public void HonorsArkUIPrefetchFlags(long id, int mode, string expected)
    {
        var tree = new AccessibilitySnapshot(Root);
        Assert.Equal(-2100000, tree.ParentId(Root));
        var nodes = tree.Search(id, (ArkUI_AccessibilitySearchMode)mode, null);
        Assert.Equal(expected, string.Join(",", nodes.Select(n => n.Id)));
    }

    [Fact]
    public void TextSearchRespectsSubtreeAndRedactsPasswords()
    {
        var tree = new AccessibilitySnapshot(Root);
        Assert.Equal(4, Assert.Single(tree.Search(-1, 0, "miko")).Id);
        Assert.Empty(tree.Search(2, 0, "MIKO"));
        Assert.Equal(3, Assert.Single(tree.Search(2, 0, "sav")).Id);
        Assert.Empty(tree.Search(-1, 0, "secret"));
    }

    [Fact]
    public void RejectsReservedOrRepeatedIds()
    {
        Assert.Throws<ArgumentException>(() => new AccessibilitySnapshot(Root with { Id = 0 }));
        Assert.Throws<ArgumentException>(() => new AccessibilitySnapshot(Root with { Id = 3 }));
    }

    [Fact]
    public void QueriesAreLazyAndInvalidationRefreshesOnDemand()
    {
        var provider = new Provider();
        var dispatcher = new PlatformDispatcher();
        List<ArkUI_AccessibilityEventType> events = [];
        using var session = new AccessibilitySession(provider, dispatcher, (type, _) => events.Add(type));
        Assert.Equal(0, provider.Queries);
        Assert.Same(session.Snapshot, session.Snapshot);
        provider.RootNode = null;
        provider.NotifyContentChanged();
        Assert.Empty(events);
        dispatcher.Drain();
        Assert.Equal([ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_PAGE_CONTENT_UPDATE], events);
        Assert.Equal(1, provider.Queries);
        Assert.Null(session.Snapshot!.Find(-1));
        Assert.Equal(2, provider.Queries);
    }

    private sealed class ChangingProvider : AccessibilityNodeProvider
    {
        private int _reads;
        public override AccessibilityNodeInfo CreateRootNode()
        {
            if (++_reads > 1) return Root;
            NotifyContentChanged();
            return Root with { Name = "Old" };
        }
    }

    [Fact]
    public void InvalidationDuringAQueryDoesNotCacheTheOldSnapshot()
    {
        using var session = new AccessibilitySession(new ChangingProvider(), new PlatformDispatcher(), (_, _) => { });
        Assert.Equal("Old", session.Snapshot!.Find(-1)!.Name);
        Assert.Same(Root, session.Snapshot!.Find(-1));
    }

    [Fact]
    public void AccessibilityFocusAndInputFocusAreIndependent()
    {
        var dispatcher = new PlatformDispatcher();
        List<ArkUI_AccessibilityEventType> events = [];
        using var session = new AccessibilitySession(new Provider(), dispatcher, (type, _) => events.Add(type));
        var tree = session.Snapshot!;
        Assert.True(session.Execute(3, ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_GAIN_ACCESSIBILITY_FOCUS));
        Assert.Equal(3, tree.Focused(2, false, session.FocusedId)?.Id);
        Assert.Equal(4, tree.Focused(-1, true, session.FocusedId)?.Id);
        Assert.Null(tree.Focused(2, true, session.FocusedId));
        Assert.Equal(4, tree.Next(3, false)?.Id);
        Assert.Equal(2, tree.Next(3, true)?.Id);
        Assert.False(session.Execute(4, ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLEAR_ACCESSIBILITY_FOCUS));
        Assert.True(session.ClearFocus());
        Assert.Equal(0, session.FocusedId);
        dispatcher.Drain();
        Assert.Equal([ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_ACCESSIBILITY_FOCUSED,
            ARKUI_ACCESSIBILITY_NATIVE_EVENT_TYPE_ACCESSIBILITY_FOCUS_CLEARED], events);
    }

    [Fact]
    public void ClickIsDeferredRevalidatedAndCancelledOnRelease()
    {
        var dispatcher = new PlatformDispatcher();
        var provider = new Provider();
        var updates = 0;
        using var session = new AccessibilitySession(provider, dispatcher, (_, _) => updates++);
        const ArkUI_Accessibility_ActionType click = ARKUI_ACCESSIBILITY_NATIVE_ACTION_TYPE_CLICK;
        Assert.False(session.Execute(6, click));
        Assert.False(session.Execute(4, click));
        var worker = new Thread(() => Assert.True(session.Execute(3, click)));
        worker.Start();
        worker.Join();
        Assert.Empty(provider.Clicks);
        dispatcher.Drain();
        Assert.Equal([3], provider.Clicks);
        Assert.True(session.Execute(3, click));
        provider.RootNode = null;
        provider.NotifyContentChanged();
        dispatcher.Drain();
        provider.RootNode = Root;
        provider.NotifyContentChanged();
        Assert.True(session.Execute(3, click));
        session.Dispose();
        provider.NotifyContentChanged();
        dispatcher.Drain();
        Assert.Equal(1, updates);
        Assert.Equal([3], provider.Clicks);
        Assert.Null(session.Snapshot);
        Assert.False(session.Execute(3, click));
    }
}
