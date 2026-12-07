using System;
using System.Collections.Generic;
using UnityEngine;

public class HauntFeed : MonoBehaviour
{
    public static HauntFeed Instance { get; private set; }

    [SerializeField] HauntFeedRow rowPrefab;
    [SerializeField] float hauntSeconds = 15f;
    [SerializeField] int maxRows = 4;
    [SerializeField] bool newestOnTop = true;

    public event Action<int> PlayerSpooked;
    public event Action<int, string> HauntStarted;

    readonly Dictionary<int, HauntFeedRow> rows = new Dictionary<int, HauntFeedRow>();
    readonly List<HauntFeedRow> order = new List<HauntFeedRow>();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public HauntFeedRow ShowHaunt(int playerId, string displayName, Sprite face, float seconds = -1f)
    {
        float time = seconds > 0f ? seconds : hauntSeconds;

        if (rows.TryGetValue(playerId, out var existing) && existing != null)
        {
            existing.Setup(playerId, displayName, face, time);
            HauntStarted?.Invoke(playerId, displayName);
            return existing;
        }

        while (order.Count >= maxRows)
        {
            var oldest = order[0];
            Forget(oldest);
            if (oldest != null) oldest.Cancel();
        }

        var row = Instantiate(rowPrefab, transform);
        if (newestOnTop) row.transform.SetAsFirstSibling();
        row.Setup(playerId, displayName, face, time);
        row.TimeUp += r => PlayerSpooked?.Invoke(r.PlayerId);
        row.Finished += Forget;

        rows[playerId] = row;
        order.Add(row);
        HauntStarted?.Invoke(playerId, displayName);
        return row;
    }

    public void Rescue(int playerId)
    {
        if (rows.TryGetValue(playerId, out var row) && row != null) row.Rescue();
    }

    public void Cancel(int playerId)
    {
        if (rows.TryGetValue(playerId, out var row) && row != null) row.Cancel();
    }

    public void ClearAll()
    {
        foreach (var row in order.ToArray()) if (row != null) row.Cancel();
    }

    public bool IsHaunted(int playerId) => rows.TryGetValue(playerId, out var row) && row != null;

    void Forget(HauntFeedRow row)
    {
        order.Remove(row);
        if (row != null && rows.TryGetValue(row.PlayerId, out var r) && r == row) rows.Remove(row.PlayerId);
    }
}
