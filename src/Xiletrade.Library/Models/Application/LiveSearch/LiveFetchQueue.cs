using System;
using System.Collections.Generic;

namespace Xiletrade.Library.Models.Application.LiveSearch;

/// <summary>
/// Live results waiting for a fetch : the newest one of each live search. The live search served the longest ago
/// goes first, so a noisy one does not take the fetches of the others.
/// </summary>
/// <remarks>Not thread safe. The times are given by the caller, from any fixed origin.</remarks>
internal sealed class LiveFetchQueue<TKey>(TimeSpan lifetime) where TKey : notnull
{
    private readonly Dictionary<TKey, (string Token, TimeSpan Time)> _pending = [];
    // order of the last fetch of each live search, none : never served
    private readonly Dictionary<TKey, long> _served = [];
    private long _turn;

    internal int Count => _pending.Count;

    /// <summary>Waits for a fetch, instead of the previous result of the same live search.</summary>
    internal void Add(TKey key, string token, TimeSpan now) => _pending[key] = (token, now);

    internal void Forget(TKey key)
    {
        _pending.Remove(key);
        _served.Remove(key);
    }

    /// <summary>Removes the results whose token is too old to be fetched.</summary>
    internal void DropExpired(TimeSpan now)
    {
        List<TKey> expired = null;
        foreach (var (key, entry) in _pending)
        {
            if (now - entry.Time > lifetime)
            {
                (expired ??= []).Add(key);
            }
        }
        foreach (var key in expired ?? [])
        {
            _pending.Remove(key);
        }
    }

    /// <summary>Result to fetch now : of the live search served the longest ago, the oldest result between equals.</summary>
    internal bool TryTake(TimeSpan now, out TKey key, out string token)
    {
        DropExpired(now);
        key = default;
        token = null;
        var found = false;
        long bestTurn = 0;
        TimeSpan bestTime = default;
        foreach (var (candidate, entry) in _pending)
        {
            var turn = _served.GetValueOrDefault(candidate);
            if (!found || turn < bestTurn || (turn == bestTurn && entry.Time < bestTime))
            {
                found = true;
                key = candidate;
                token = entry.Token;
                bestTurn = turn;
                bestTime = entry.Time;
            }
        }
        if (!found)
        {
            return false;
        }
        _pending.Remove(key);
        _served[key] = ++_turn;
        return true;
    }
}
