using System.Collections.Concurrent;

namespace NorthBank.Web.Services;

// shortcut: tries are counted in memory, so a restart gives every model fresh tries and old entries stay until then; fine for a 30-minute window
public class LlmTryCounter
{
    private readonly ConcurrentDictionary<(long, int), (int Count, DateTime Last)> tries = new();

    // a model may be asked again only after `gap` has passed since its last try, and at most `max` times
    public bool CanTry(long transactionId, int modelId, int max, TimeSpan gap)
    {
        if (!tries.TryGetValue((transactionId, modelId), out var t)) return true;
        return t.Count < max && DateTime.UtcNow - t.Last >= gap;
    }

    public void Record(long transactionId, int modelId) =>
        tries.AddOrUpdate((transactionId, modelId), (1, DateTime.UtcNow), (_, t) => (t.Count + 1, DateTime.UtcNow));
}
