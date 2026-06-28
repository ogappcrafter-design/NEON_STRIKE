// Assets/Scripts/UI/ScoreboardController.cs
// Neon Strike — SCOREBOARD
// Hold-to-show (default Tab) panel listing both teams. Rows are pooled and
// populated from TeamManager. KDA columns read per-hero combat stats when a
// CombatStats component is present; otherwise show level/alive state.
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class ScoreboardController : MonoBehaviour
{
    [Header("Toggle")]
    public KeyCode toggleKey = KeyCode.Tab;
    public GameObject panel;

    [Header("Rows")]
    public Transform architectureColumn;
    public Transform stripColumn;
    public TMP_Text rowPrefab;

    private readonly List<TMP_Text> rows = new();

    void Update()
    {
        bool show = Input.GetKey(toggleKey);
        if (panel != null && panel.activeSelf != show) panel.SetActive(show);
        if (show) Refresh();
    }

    private void Refresh()
    {
        if (TeamManager.Instance == null) return;
        int idx = 0;
        idx = Fill(NeonTeam.Architecture, architectureColumn, idx);
        idx = Fill(NeonTeam.Strip, stripColumn, idx);
        for (int i = idx; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
    }

    private int Fill(NeonTeam team, Transform col, int idx)
    {
        foreach (var hero in TeamManager.Instance.GetHeroes(team))
        {
            var row = Row(idx++, col);
            row.color = NeonPalette.TeamColor(team);
            string state = hero.IsAlive ? $"Lv{hero.level.Value}" : "DEAD";
            row.text = $"{hero.HeroName,-14} {state,-6}  {Mathf.CeilToInt(hero.currentHP.Value)}hp";
        }
        return idx;
    }

    private TMP_Text Row(int i, Transform parent)
    {
        while (rows.Count <= i) rows.Add(Instantiate(rowPrefab, parent));
        var r = rows[i];
        r.transform.SetParent(parent, false);
        r.gameObject.SetActive(true);
        return r;
    }
}
