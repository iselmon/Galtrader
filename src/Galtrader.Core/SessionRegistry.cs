using System.Collections.Concurrent;

namespace Galtrader.Core;

/// <summary>Tracks which trader ids currently have a live session.</summary>
public sealed class SessionRegistry
{
    private readonly ConcurrentDictionary<string, GameSession> _byId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<GameSession, byte> _all = new();

    public void Add(GameSession s) => _all[s] = 1;
    public void Remove(GameSession s)
    {
        _all.TryRemove(s, out _);
        foreach (var kv in _byId.Where(kv => kv.Value == s).ToList())
            _byId.TryRemove(kv.Key, out _);
    }

    public bool TryClaim(string id, GameSession s) => _byId.TryAdd(id, s);

    public void Release(string id, GameSession s)
    {
        if (_byId.TryGetValue(id, out var cur) && cur == s) _byId.TryRemove(id, out _);
    }

    public bool IsOnline(string id) => _byId.ContainsKey(id);

    public IReadOnlyCollection<GameSession> Sessions => _all.Keys.ToList();
    public int Count => _all.Count;
}
