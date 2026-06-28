// Assets/Scripts/UI/Minimap.cs
// Neon Strike — MINIMAP
// Diamond-oriented minimap (per UI spec) that plots heroes, structures, and
// objectives as blips. Enemy heroes are only plotted when VisionManager says
// they're on this team's minimap — so NON never shows, etc. Blips are pooled.
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class Minimap : MonoBehaviour
{
    [Header("World bounds (THE STRIP ~980x980)")]
    public Vector2 worldMin = new Vector2(0, 0);
    public Vector2 worldSize = new Vector2(980, 980);

    [Header("UI")]
    public RectTransform mapRect;        // the diamond map area
    public Image blipPrefab;
    [Tooltip("Rotate 45° for the diamond orientation from the UI spec.")]
    public bool diamondOrientation = true;

    private readonly List<Image> pool = new();
    private NeonTeam localTeam = NeonTeam.None;

    void Update()
    {
        var local = HUDUtil.LocalHero();
        if (local != null) localTeam = local.Team;

        int used = 0;
        foreach (var hero in TeamManager.Instance != null ? TeamManager.Instance.AllHeroes() : new List<BaseHero>())
        {
            if (hero == null || !hero.IsAlive) continue;
            bool ally = hero.Team == localTeam;
            if (!ally && VisionManager.Instance != null && !VisionManager.Instance.ShowsOnMinimap(hero, localTeam))
                continue;

            var blip = Blip(used++);
            blip.color = ally ? NeonPalette.AcidGreen : NeonPalette.NeonPink;
            blip.rectTransform.anchoredPosition = WorldToMap(hero.transform.position);
        }

        for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
    }

    private Image Blip(int i)
    {
        while (pool.Count <= i) { var b = Instantiate(blipPrefab, mapRect); pool.Add(b); }
        pool[i].enabled = true;
        return pool[i];
    }

    private Vector2 WorldToMap(Vector3 world)
    {
        float u = Mathf.Clamp01((world.x - worldMin.x) / worldSize.x);
        float v = Mathf.Clamp01((world.z - worldMin.y) / worldSize.y);
        Vector2 size = mapRect.rect.size;
        Vector2 p = new Vector2((u - 0.5f) * size.x, (v - 0.5f) * size.y);
        if (diamondOrientation) p = Rotate45(p);
        return p;
    }

    private static Vector2 Rotate45(Vector2 p)
    {
        const float c = 0.70710678f; // cos/sin 45
        return new Vector2(p.x * c - p.y * c, p.x * c + p.y * c);
    }
}
