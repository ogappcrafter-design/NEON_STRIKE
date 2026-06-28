// Assets/Scripts/UI/ChampionSelectController.cs
// Neon Strike — CHAMPION SELECT
// Client-side champion select grid. Transport-agnostic: it raises events when
// the player hovers/picks/locks, and exposes methods for a networking bridge
// (NGO lobby or the backend socket) to push the shared lobby state back.
//
// Easter egg from the UI spec: when a Family Bond pair is on the same team
// (e.g. Father + Nine/Little Dove/Rex), a gold connector line is drawn between
// their portraits — hook RenderFamilyBond() from the bridge.
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

public class ChampionSelectController : MonoBehaviour
{
    [Serializable] public class HeroEntry { public string heroName; public Sprite portrait; }

    [Header("Roster")]
    public List<HeroEntry> roster = new();      // 21 Season-1 heroes

    [Header("UI")]
    public Transform gridContent;
    public Button portraitPrefab;
    public Image splashPreview;
    public TMP_Text nameLabel;
    public Button lockInButton;
    public TMP_Text timerLabel;

    [Header("Events (bridge subscribes)")]
    public UnityEngine.Events.UnityEvent<string> onHeroHovered;
    public UnityEngine.Events.UnityEvent<string> onHeroLocked;

    private string hovered;
    private string locked;
    private readonly HashSet<string> takenByTeam = new();

    void Start()
    {
        BuildGrid();
        if (lockInButton != null) lockInButton.onClick.AddListener(LockIn);
    }

    private void BuildGrid()
    {
        if (gridContent == null || portraitPrefab == null) return;
        foreach (var entry in roster)
        {
            var btn = Instantiate(portraitPrefab, gridContent);
            var img = btn.GetComponent<Image>();
            if (img != null && entry.portrait != null) img.sprite = entry.portrait;
            string hero = entry.heroName;
            btn.onClick.AddListener(() => Hover(hero));
        }
    }

    private void Hover(string hero)
    {
        if (takenByTeam.Contains(hero)) return;
        hovered = hero;
        if (nameLabel != null) nameLabel.text = hero;
        var entry = roster.Find(r => r.heroName == hero);
        if (splashPreview != null && entry != null) splashPreview.sprite = entry.portrait;
        onHeroHovered?.Invoke(hero);
    }

    private void LockIn()
    {
        if (string.IsNullOrEmpty(hovered) || takenByTeam.Contains(hovered)) return;
        locked = hovered;
        onHeroLocked?.Invoke(locked);
    }

    // ── Bridge callbacks (server/lobby pushes shared state) ──────────────────
    public void SetTeammatePick(string hero) { if (!string.IsNullOrEmpty(hero)) takenByTeam.Add(hero); }
    public void SetTimer(float seconds) { if (timerLabel != null) timerLabel.text = Mathf.CeilToInt(seconds).ToString(); }

    /// <summary>Family Bond easter egg: draw a gold connector between two portraits.</summary>
    public void RenderFamilyBond(RectTransform a, RectTransform b, UILineRenderer line)
    {
        if (line == null || a == null || b == null) return;
        line.color = NeonPalette.Gold;
        line.SetEndpoints(a.anchoredPosition, b.anchoredPosition);
    }
}
