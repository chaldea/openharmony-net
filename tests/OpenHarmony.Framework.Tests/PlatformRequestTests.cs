using System.Text.Json;
using OpenHarmony.Hosting;

namespace OpenHarmony.Framework.Tests;

public class PlatformRequestTests
{
    [Fact]
    public async Task RequestsAreCorrelatedAndTeardownCancelsUnfinishedCalls()
    {
        var first = PlatformRequests.Send("select", "图片");
        var second = PlatformRequests.Send("read");
        var abandoned = PlatformRequests.Send("read");
        var a = Take();
        var b = Take();
        Assert.Equal("图片", a[2]);
        Reply(b[0], "ok", "content");
        Reply(a[0], "cancel");
        Assert.Equal("content", (await second).Single());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        PlatformRequests.CancelAll();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        Assert.Equal(0, PlatformRequests.Read([]));
    }

    private static string[] Take()
    {
        var bytes = new byte[PlatformRequests.Read([])];
        Assert.Equal(bytes.Length, PlatformRequests.Read(bytes));
        return JsonSerializer.Deserialize<string[]>(bytes)!;
    }

    private static void Reply(params string[] values) =>
        PlatformRequests.Complete(JsonSerializer.SerializeToUtf8Bytes(values));
}
