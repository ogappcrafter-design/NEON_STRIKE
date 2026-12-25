// Assets/NeonStrike/Scripts/Map/StrikeSurgeFX.cs
// We Who Remain — what every player sees and hears of THE STRIKE SURGE (map design doc, Dynamic Map Events).
//
// Every 7 minutes from 7:00 The Channel surges for 45 s: double damage, and it floods wider. This makes it a moment:
//   from 1:00 out   a countdown chip under the clock
//   10 s out        "STRIKE SURGE INCOMING" banner + the building tone the community learns to fear
//   0:00            "STRIKE SURGE" slam, impact, The Channel blazes and throws sparks and lightning,
//                   the whole map shifts warmer, a low STRIKE hum under everything
//   45 s later      it settles, the light comes back
// Client-side only (runs on the host too). Timing comes from GameManager's synced game clock, so every phone
// agrees without extra network messages. The gameplay half (damage, flooding) is in GameManager + TheChannel.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StrikeSurgeFX : MonoBehaviour
{
    static readonly Color SurgePink = new Color(1f, 0.22f, 0.78f);
    static readonly Color SurgeCyan = new Color(0.25f, 0.95f, 1f);
    static readonly Color WarmShift = new Color(1f, 0.62f, 0.5f);

    RectTransform canvas, chip, banner;
    TMP_Text chipText, bannerTitle, bannerSub;
    CanvasGroup chipGroup, bannerGroup;

    AudioSource riserSrc, humSrc;
    AudioClip riserClip, humClip;

    // River renderers and their own colours
    readonly List<Renderer> river = new List<Renderer>();
    readonly List<Color> riverEmission = new List<Color>(), riverColor = new List<Color>();
    readonly List<(Transform t, float halfWidth, float halfLength)> segments = new List<(Transform, float, float)>();
    MaterialPropertyBlock block;
    readonly List<NeonFXInstance> arcs = new List<NeonFXInstance>();   // red/blue electricity crawling along the river

    // Map light before the surge
    Light sun;
    Color sunColor, ambient, ambientSky, ambientEquator, ambientGround, fogColor;
    float sunIntensity;
    bool lightsSaved;

    int warnedFor = -1, startedFor = -1;
    bool surging;
    float surgeBegan, bannerUntil, nextSpark, nextCrack;
    float warm;   // 0..1 how far the map has shifted

    GameManager gm;

    static StrikeSurgeFX inst;

    /// <summary>The big centre-screen banner, for other map events (Rubble). Falls back to a toast.</summary>
    public static void Banner(string title, string sub, float seconds, Color c)
    {
        if (inst != null && inst.banner != null) inst.ShowBanner(title, sub, seconds, c);
        else HUDManager.PostToast($"{title} · {sub}", seconds);
    }

    void Start()
    {
        inst = this;
        gm = GetComponent<GameManager>();
        block = new MaterialPropertyBlock();
        BuildUi();
        FindRiver();
    }

    void OnDestroy()
    {
        StopArcs();
        RestoreLights();
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Update()
    {
        if (gm == null) gm = GameManager.Instance;
        if (gm == null || !gm.IsSpawned || !gm.gameActive.Value) { HideChip(); return; }

        float t = gm.gameTime.Value;
        int index = gm.SurgeIndexAt(t);              // which surge is running (0 = none yet)
        bool active = gm.SurgeActiveAt(t);
        float next = gm.NextSurgeAt(t);
        float until = next - t;

        // ── countdown and warning ──
        if (!active)
        {
            if (until <= 60f) ShowChip($"STRIKE SURGE  {Clock(until)}", until <= 10f ? SurgePink : new Color(1f, 0.6f, 0.9f), until <= 10f);
            else HideChip();

            int upcoming = Mathf.RoundToInt(next / Mathf.Max(1f, gm.surgeCycleInterval));
            if (until <= 10f && warnedFor != upcoming)
            {
                warnedFor = upcoming;
                ShowBanner("STRIKE SURGE INCOMING", "Get out of The Channel", 10.5f, SurgePink);
                PlayRiser(until);
            }
            if (until <= 10f && warnedFor == upcoming)
                bannerSub.text = $"Get out of The Channel  ·  {Mathf.CeilToInt(until)}";
        }

        // ── the surge itself ──
        if (active && startedFor != index)
        {
            startedFor = index;
            surging = true;
            surgeBegan = Time.time;
            ShowBanner("STRIKE SURGE", "The Channel overflows", 3.2f, SurgePink);
            Sfx.UI("gen_shockwave", 1f, 0.7f);
            Sfx.UI("gen_explosion", 0.7f, 0.55f);
            Sfx.UI("surge_strike", 0.9f, 0.9f);
            StartHum();
            StartArcs();
            SaveLights();
            if (riserSrc != null) riserSrc.Stop();
        }
        if (active)
        {
            float left = gm.surgeLength - (t - gm.SurgeStartOf(index));
            ShowChip($"SURGE  {Clock(left)}", SurgePink, true);
        }
        if (!active && surging)
        {
            surging = false;
            HUDManager.PostToast("The Channel settles. For now.", 2.5f);
            StopHum();
            StopArcs();
        }

        float targetWarm = active ? 1f : 0f;
        warm = Mathf.MoveTowards(warm, targetWarm, Time.deltaTime / (active ? 1.6f : 2.5f));
        ApplyRiverGlow(active, until);
        ApplyLights();
        if (active) Sparks();

        // banner fade
        if (bannerGroup != null)
        {
            float a = Time.time < bannerUntil ? 1f : 0f;
            bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, a, Time.deltaTime * (a > 0f ? 6f : 2f));
            float pulse = 1f + Mathf.Sin(Time.time * 9f) * 0.03f * bannerGroup.alpha;
            banner.localScale = new Vector3(pulse, pulse, 1f);
            banner.gameObject.SetActive(bannerGroup.alpha > 0.01f);
        }
    }

    static string Clock(float s)
    {
        int n = Mathf.Max(0, Mathf.CeilToInt(s));
        return $"{n / 60}:{n % 60:00}";
    }

    // ── UI ─────────────────────────────────────────────────────────────────

    void BuildUi()
    {
        canvas = NeonUi.Canvas("Strike Surge UI", 40);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;        // never blocks a tap

        chip = NeonUi.Rect("Surge Countdown", canvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -108), new Vector2(330, 40));
        chipGroup = chip.gameObject.AddComponent<CanvasGroup>();
        var chipBody = NeonUi.Glass(chip, SurgePink, 0.85f, 2f);
        chipBody.raycastTarget = false;
        chipText = NeonUi.Label(chip, "", 26, Color.white);
        chip.gameObject.SetActive(false);

        banner = NeonUi.Rect("Surge Banner", canvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -250), new Vector2(1100, 200));
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        var glow = NeonUi.Img(NeonUi.Fill("Glow", banner), new Color(SurgePink.r, SurgePink.g, SurgePink.b, 0.16f), false);
        glow.sprite = NeonStyle.SoftDot;
        bannerTitle = NeonUi.Label(NeonUi.Rect("Title", banner, new Vector2(0, 0.38f), new Vector2(1, 1), Vector2.zero, Vector2.zero), "STRIKE SURGE", 110, SurgePink);
        bannerSub = NeonUi.Label(NeonUi.Rect("Sub", banner, new Vector2(0, 0), new Vector2(1, 0.38f), Vector2.zero, Vector2.zero), "", 34, new Color(1f, 0.85f, 0.95f));
        banner.gameObject.SetActive(false);
    }

    void ShowChip(string text, Color accent, bool pulse)
    {
        if (chip == null) return;
        if (!chip.gameObject.activeSelf) chip.gameObject.SetActive(true);
        chipText.text = text;
        chipText.color = Color.Lerp(accent, Color.white, 0.35f);
        chipGroup.alpha = pulse ? 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 4f)) : 0.9f;
    }

    void HideChip() { if (chip != null && chip.gameObject.activeSelf) chip.gameObject.SetActive(false); }

    void ShowBanner(string title, string sub, float seconds, Color c)
    {
        if (banner == null) return;
        bannerTitle.text = title;
        bannerTitle.color = c;
        bannerSub.text = sub;
        bannerUntil = Time.time + seconds;
        banner.gameObject.SetActive(true);
    }

    // ── The Channel ────────────────────────────────────────────────────────

    void FindRiver()
    {
        var root = GameObject.Find("THE CHANNEL");
        if (root == null) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.sharedMaterial == null) continue;
            var m = r.sharedMaterial;
            river.Add(r);
            riverEmission.Add(m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black);
            riverColor.Add(m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
        }
        foreach (var ch in root.GetComponentsInChildren<TheChannel>())
        {
            var box = ch.GetComponent<BoxCollider>();
            if (box == null) continue;
            segments.Add((ch.transform, box.size.x * 0.5f, box.size.z * 0.5f));
        }
    }

    void ApplyRiverGlow(bool active, float until)
    {
        if (river.Count == 0) return;
        // builds through the 10 s warning, blazes and throbs during the surge
        float build = !active && until <= 10f ? 1f - until / 10f : 0f;
        float throb = active ? 0.5f + 0.5f * Mathf.Sin((Time.time - surgeBegan) * 5.5f) : 0f;
        float glow = Mathf.Max(warm * (2.6f + 1.2f * throb), build * 1.4f);
        if (glow < 0.001f && !active)
        {
            for (int i = 0; i < river.Count; i++) if (river[i] != null) river[i].SetPropertyBlock(null);
            return;
        }
        Color hue = Color.Lerp(SurgePink, SurgeCyan, 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f));
        for (int i = 0; i < river.Count; i++)
        {
            var r = river[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            Color e = riverEmission[i];
            float baseLum = Mathf.Max(0.4f, e.maxColorComponent);
            block.SetColor("_EmissionColor", Color.Lerp(e, hue * baseLum, Mathf.Clamp01(glow * 0.4f)) * (1f + glow));
            block.SetColor("_Color", Color.Lerp(riverColor[i], Color.Lerp(riverColor[i], hue, 0.35f) * 1.35f, Mathf.Clamp01(glow * 0.5f)));
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Lightning, sparks and electric drain bursting along the river while it surges.</summary>
    void Sparks()
    {
        if (segments.Count == 0 || Time.time < nextSpark || !NeonFX.Enabled) return;
        nextSpark = Time.time + Random.Range(0.12f, 0.28f);
        var s = segments[Random.Range(0, segments.Count)];
        if (s.t == null) return;
        Vector3 p = s.t.position + s.t.right * Random.Range(-s.halfWidth, s.halfWidth) + s.t.forward * Random.Range(-s.halfLength, s.halfLength);
        p.y = 0.1f;
        float roll = Random.value;
        Color tint = Random.value < 0.6f ? SurgePink : SurgeCyan;
        if (roll < 0.25f && Time.time >= nextCrack)
        {
            nextCrack = Time.time + Random.Range(0.9f, 1.8f);
            Sfx.At("surge_strike", p, 0.6f, Random.Range(0.9f, 1.1f));
        }
        if (roll < 0.12f) NeonFX.Play("Lightning", p, Random.Range(2.2f, 3.4f), tint);
        else if (roll < 0.25f) NeonFX.Play("CartoonBolt", p, Random.Range(2.4f, 3.4f), tint, 0.55f);
        else if (roll < 0.55f) NeonFX.Play("ElectricDrain", p, Random.Range(1.6f, 2.4f), tint, 0f, true);
        else if (roll < 0.85f) NeonFX.Play("SparkCloud", p + Vector3.up * 0.4f, Random.Range(1.4f, 2.2f), tint);
        else NeonFX.Play("PurpleWave", p, Random.Range(2.5f, 3.5f), tint, 0f, true);
    }

    void StartArcs()
    {
        StopArcs();
        if (!NeonFX.Enabled) return;
        for (int i = 0; i < segments.Count; i++)
        {
            var s = segments[i];
            if (s.t == null) continue;
            Vector3 a = s.t.position - s.t.forward * s.halfLength, b = s.t.position + s.t.forward * s.halfLength;
            a.y = b.y = 0.05f;
            Color c = (i % 2 == 0 ? SurgePink : SurgeCyan) * 1.4f;
            var fx = NeonFX.PlayBeam("ElectricArc", a, b, s.halfWidth * 1.7f, c, -1f, flat: true, delay: i * 0.05f);
            if (fx != null) arcs.Add(fx);
        }
    }

    void StopArcs()
    {
        foreach (var fx in arcs) if (fx != null && fx.isActiveAndEnabled) fx.Stop();
        arcs.Clear();
    }

    // ── Map light: warmer for the surge (design doc: "the entire map shifts color temperature warmer") ──

    void SaveLights()
    {
        if (lightsSaved) return;
        lightsSaved = true;
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsOfType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { sunColor = sun.color; sunIntensity = sun.intensity; }
        ambient = RenderSettings.ambientLight;
        ambientSky = RenderSettings.ambientSkyColor;
        ambientEquator = RenderSettings.ambientEquatorColor;
        ambientGround = RenderSettings.ambientGroundColor;
        fogColor = RenderSettings.fogColor;
    }

    void ApplyLights()
    {
        if (!lightsSaved) return;
        float k = warm * 0.32f;
        if (sun != null)
        {
            sun.color = Color.Lerp(sunColor, sunColor * WarmShift * 1.15f, k);
            sun.intensity = sunIntensity * (1f + 0.12f * warm);
        }
        RenderSettings.ambientLight = Color.Lerp(ambient, ambient * WarmShift * 1.2f, k);
        RenderSettings.ambientSkyColor = Color.Lerp(ambientSky, ambientSky * WarmShift * 1.2f, k);
        RenderSettings.ambientEquatorColor = Color.Lerp(ambientEquator, ambientEquator * WarmShift * 1.2f, k);
        RenderSettings.ambientGroundColor = Color.Lerp(ambientGround, ambientGround * WarmShift * 1.2f, k);
        RenderSettings.fogColor = Color.Lerp(fogColor, Color.Lerp(fogColor, SurgePink, 0.4f), k);
        if (warm <= 0f && !surging) RestoreLights();
    }

    void RestoreLights()
    {
        if (!lightsSaved) return;
        lightsSaved = false;
        if (sun != null) { sun.color = sunColor; sun.intensity = sunIntensity; }
        RenderSettings.ambientLight = ambient;
        RenderSettings.ambientSkyColor = ambientSky;
        RenderSettings.ambientEquatorColor = ambientEquator;
        RenderSettings.ambientGroundColor = ambientGround;
        RenderSettings.fogColor = fogColor;
    }

    // ── Sound: made here, so there's no file to forget ─────────────────────

    void PlayRiser(float secondsLeft)
    {
        if (riserClip == null) riserClip = MakeRiser(10f);
        if (riserSrc == null) riserSrc = NewSource("Surge Riser", false);
        riserSrc.clip = riserClip;
        riserSrc.volume = 0.8f;
        riserSrc.time = Mathf.Clamp(10f - secondsLeft, 0f, riserClip.length - 0.05f);   // joining late: in step
        riserSrc.Play();
    }

    void StartHum()
    {
        if (humClip == null) humClip = MakeHum(4f);
        if (humSrc == null) humSrc = NewSource("Surge Hum", true);
        humSrc.clip = humClip;
        humSrc.volume = 0.32f;
        humSrc.Play();
    }

    void StopHum() { if (humSrc != null) humSrc.Stop(); }

    AudioSource NewSource(string name, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
        return s;
    }

    /// <summary>The building tone: a growling stack that rises in pitch and pulses faster and faster for ten seconds.</summary>
    static AudioClip MakeRiser(float seconds)
    {
        const int rate = 22050;
        int n = Mathf.CeilToInt(seconds * rate);
        var data = new float[n];
        double phase = 0, tremPhase = 0;
        var rng = new System.Random(7);
        float noiseLp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, k = t / seconds;
            float freq = 42f * Mathf.Pow(2f, k * 2.3f);                       // ~42 Hz up to ~200 Hz
            phase += 2.0 * Mathf.PI * freq / rate;
            tremPhase += 2.0 * Mathf.PI * Mathf.Lerp(3f, 18f, k * k) / rate;
            float s = 0f;
            for (int h = 1; h <= 6; h++) s += Mathf.Sin((float)(phase * h)) / (h * 1.15f);
            noiseLp += ((float)rng.NextDouble() * 2f - 1f - noiseLp) * Mathf.Lerp(0.02f, 0.25f, k);
            s = s * 0.55f + noiseLp * 0.6f * k;
            float trem = 0.65f + 0.35f * Mathf.Sin((float)tremPhase);
            float env = Mathf.Pow(k, 1.4f) * 0.9f + 0.05f;
            if (t > seconds - 0.06f) env *= (seconds - t) / 0.06f;
            data[i] = Mathf.Clamp(s * trem * env * 0.55f, -1f, 1f);
        }
        var clip = AudioClip.Create("StrikeSurgeRiser", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>The STRIKE hum under the surge: two low tones beating against each other. Loops seamlessly.</summary>
    static AudioClip MakeHum(float seconds)
    {
        const int rate = 22050;
        int n = Mathf.CeilToInt(seconds * rate);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            // whole cycles over the loop so it never clicks: 55, 56.25 (beat 1.25 Hz), 110 and 165 Hz
            float s = Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.8f * Mathf.Sin(2f * Mathf.PI * 56.25f * t)
                    + 0.35f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 165f * t);
            data[i] = s * 0.22f;
        }
        var clip = AudioClip.Create("StrikeSurgeHum", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
