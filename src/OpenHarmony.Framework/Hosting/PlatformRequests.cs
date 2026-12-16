using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenHarmony.Hosting;

// Stage pulls requests on its existing UI timer. Only metadata crosses N-API, never file contents.
internal static class PlatformRequests
{
    private static readonly Lock Gate = new();
    private static readonly Queue<byte[]> Outgoing = new();
    private static readonly Dictionary<string, TaskCompletionSource<string[]>> Pending = new();

    internal static Task<string[]> Send(string operation, params string[] args)
    {
        var id = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.SerializeToUtf8Bytes([id, operation, .. args], PlatformJson.Default.StringArray);
        if (payload.Length >= 1024 * 1024) throw new ArgumentException("Platform request exceeds 1 MiB.");
        var completion = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (Gate)
        {
            Pending.Add(id, completion);
            Outgoing.Enqueue(payload);
        }
        return completion.Task;
    }

    internal static int Read(Span<byte> buffer)
    {
        lock (Gate)
        {
            if (!Outgoing.TryPeek(out var request)) return 0;
            if (buffer.Length >= request.Length) Outgoing.Dequeue().CopyTo(buffer);
            return request.Length;
        }
    }

    internal static void Complete(ReadOnlySpan<byte> data)
    {
        var result = JsonSerializer.Deserialize(data, PlatformJson.Default.StringArray);
        if (result is not { Length: >= 2 }) return;
        if (result[0] == "motion")
        {
            PlatformServices.Motion(result);
            return;
        }
        TaskCompletionSource<string[]>? completion;
        lock (Gate)
            if (!Pending.Remove(result[0], out completion)) return;

        var message = result.ElementAtOrDefault(2);
        switch (result[1])
        {
            case "ok": completion.TrySetResult(result[2..]); break;
            case "cancel": completion.TrySetCanceled(); break;
            case "denied": completion.TrySetException(new UnauthorizedAccessException(message)); break;
            case "unsupported": completion.TrySetException(new PlatformNotSupportedException(message)); break;
            default: completion.TrySetException(new IOException(message)); break;
        }
    }

    internal static void CancelAll()
    {
        lock (Gate)
        {
            Outgoing.Clear();
            foreach (var completion in Pending.Values) completion.TrySetCanceled();
            Pending.Clear();
        }
    }
}

[JsonSerializable(typeof(string[]))]
internal partial class PlatformJson : JsonSerializerContext;
