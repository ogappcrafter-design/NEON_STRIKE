// Assets/Scripts/UI/KillFeed.cs
// Neon Strike — KILL FEED
// Scrolling notifications for kills/objectives. GameManager (or hero death)
// raises entries via the static Push() so any system can post without a
// reference. Entries fade after a few seconds.
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class KillFeed : MonoBehaviour
{
    public static KillFeed Instance { get; private set; }

    [Header("Layout")]
    public RectTransform content;
    public TMP_Text entryPrefab;
    public int maxEntries = 5;
    public float entryLifetime = 6f;

    private readonly Queue<(TMP_Text text, float born)> entries = new();

    void Awake() => Instance = this;

    /// <summary>Post a feed line. killerTeam tints it.</summary>
    public static void Push(string message, NeonTeam killerTeam = NeonTeam.None)
        => Instance?.Add(message, killerTeam);

    private void Add(string message, NeonTeam team)
    {
        if (entryPrefab == null || content == null) return;
        var t = Instantiate(entryPrefab, content);
        t.text = message;
        t.color = team == NeonTeam.None ? NeonPalette.Gold : NeonPalette.TeamColor(team);
        entries.Enqueue((t, Time.time));
        while (entries.Count > maxEntries) Remove();
    }

    void Update()
    {
        if (entries.Count > 0 && Time.time - entries.Peek().born > entryLifetime) Remove();
    }

    private void Remove()
    {
        var e = entries.Dequeue();
        if (e.text != null) Destroy(e.text.gameObject);
    }
}
