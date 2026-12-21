using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The STRIKE warning (Dec 20, Kayla): buying a STRIKE sacrifice item doesn't just happen. The screen goes dark,
/// violet veins creep in from the edges in time with a slow heartbeat, ash falls, and a confession types itself out:
/// what the STRIKE will do to your body, what it gives, what it takes, and where your Debt ends up. Then you have to
/// press and HOLD to go through with it; the heartbeat speeds up while you hold. Let go and it calms back down.
/// Sad, regretful, and powerful.
/// </summary>
public class StrikeWarning : MonoBehaviour
{
    static StrikeWarning open;
    static readonly Color Bruise  = new Color(0.86f, 0.12f, 0.62f);
    static readonly Color Violet  = new Color(0.62f, 0.25f, 1f);
    static readonly Color Blood   = new Color(1f, 0.23f, 0.36f);
    static readonly Color Ash     = new Color(0.78f, 0.76f, 0.82f);

    ItemDefinition item;
    Action confirm;
    RectTransform root, holdFill, card;
    CanvasGroup group;
    Image veins, vignette, holdBody, flash;
    TMP_Text body, holdLabel, breakWarn;
    RectTransform[] motes;
    float[] moteSpeed;
    AudioSource heart, drone;
    float hold, opened;
    bool holding, done, typed;
    const float HoldSeconds = 1.6f;

    /// <summary>Show the warning for a STRIKE item; <paramref name="onConfirm"/> runs only if they hold to the end.</summary>
    public static void Show(ItemDefinition item, CorruptionSystem cs, Action onConfirm)
    {
        if (item == null) return;
        if (open != null) Destroy(open.gameObject);
        var go = new GameObject("StrikeWarning");
        open = go.AddComponent<StrikeWarning>();
        open.item = item; open.confirm = onConfirm;
        open.Build(cs);
    }

    /// <summary>Everyone near someone who just took STRIKE sees it go in.</summary>
    public static void PlayInjected(Transform hero)
    {
        if (hero == null) return;
        Vector3 p = hero.position;
        NeonFX.Play("ElectricDrain", p, 3.2f, Bruise, 0f, true);
        NeonFX.Play("PurpleWave", p, 3.8f, Violet, 0f, true);
        NeonFX.Play("SparkCloud", p + Vector3.up * 1.2f, 1.8f, Bruise);
        Sfx.At("gen_ult_cast", p, 0.7f, 0.62f);
        Sfx.At("status_burn", p, 0.55f, 0.7f);
    }

    // ── layout ───────────────────────────────────────────────────────────────
    void Build(CorruptionSystem cs)
    {
        opened = Time.unscaledTime;
        root = NeonUi.Canvas("StrikeWarningCanvas", 950);
        root.SetParent(transform, false);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // darkness, then a bruise-coloured vignette and veins that pulse with the heart
        NeonUi.Img(NeonUi.Fill("Dark", root), new Color(0.01f, 0.0f, 0.02f, 0.93f));          // also eats taps behind it
        vignette = NeonUi.Img(NeonUi.Fill("Vignette", root), Color.white, false);
        vignette.sprite = Sprite.Create(VignetteTex(), new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
        veins = NeonUi.Img(NeonUi.Fill("Veins", root), new Color(0.55f, 0.1f, 0.6f, 0.0f), false);
        veins.sprite = Sprite.Create(VeinTex(), new Rect(0, 0, 512, 512), new Vector2(0.5f, 0.5f));

        // falling ash
        motes = new RectTransform[26]; moteSpeed = new float[motes.Length];
        var rng = new System.Random(item.itemId.GetHashCode());
        for (int i = 0; i < motes.Length; i++)
        {
            var m = NeonUi.Rect("Ash", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                new Vector2((float)rng.NextDouble() * 1900f - 950f, (float)rng.NextDouble() * 1100f - 550f),
                                Vector2.one * (3f + (float)rng.NextDouble() * 5f));
            var img = NeonUi.Img(m, i % 3 == 0 ? new Color(Bruise.r, Bruise.g, Bruise.b, 0.5f) : new Color(Ash.r, Ash.g, Ash.b, 0.25f), false);
            img.sprite = NeonStyle.SoftDot;
            motes[i] = m; moteSpeed[i] = 14f + (float)rng.NextDouble() * 26f;
        }

        card = NeonUi.Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1400, 900));

        var cap = NeonUi.Label(NeonUi.Rect("Caption", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1200, 40)),
                               "THIS CANNOT BE UNDONE", 24, new Color(Ash.r, Ash.g, Ash.b, 0.6f));
        cap.characterSpacing = 28; cap.fontStyle = FontStyles.Normal;

        // the item: its picture (if Kayla's art is in) and its name in bruised neon
        if (item.icon != null)
        {
            var art = NeonUi.Rect("Art", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(330, 176));
            var ai = art.gameObject.AddComponent<Image>(); ai.sprite = item.icon; ai.preserveAspect = true; ai.raycastTarget = false;
            ai.color = new Color(1f, 0.86f, 1f, 1f);
        }
        float y = item.icon != null ? -305f : -130f;
        var name = NeonUi.Label(NeonUi.Rect("Name", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1200, 90)),
                                item.displayName.ToUpperInvariant(), 72, Color.Lerp(Bruise, Color.white, 0.25f));
        name.characterSpacing = 8;

        // the confession, typed out slowly
        body = NeonUi.Label(NeonUi.Rect("Warning", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y - 150), new Vector2(1100, 190)),
                            item.warning ?? "", 30, Ash);
        body.fontStyle = FontStyles.Italic; body.enableAutoSizing = true; body.fontSizeMin = 18; body.fontSizeMax = 30;
        body.lineSpacing = 8; body.maxVisibleCharacters = 0;

        // what it gives (power) and what it takes (you)
        // (two lines each, so Kayla's full stat and cost lines fit without shrinking to nothing)
        var gives = NeonUi.Label(NeonUi.Rect("Gives", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-340, y - 300), new Vector2(640, 84)),
                                 "IT GIVES\n<color=#FFFFFF>" + item.statLine + "</color>", 26, Color.Lerp(Violet, Color.white, 0.35f));
        gives.characterSpacing = 2; gives.fontSizeMin = 17f; gives.lineSpacing = 6;
        var takes = NeonUi.Label(NeonUi.Rect("Takes", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(340, y - 300), new Vector2(640, 84)),
                                 "IT TAKES\n<color=#FFC4CF>" + (string.IsNullOrEmpty(item.costLine) ? "SOMETHING" : item.costLine) + "</color>", 26, Blood);
        takes.characterSpacing = 2; takes.fontSizeMin = 17f; takes.lineSpacing = 6;

        // Debt: where you are, where this leaves you, and whether The Break follows
        float debt = cs != null ? cs.corruptionDebt.Value : 0f, after = debt + item.corruptionOnPurchase;
        var meter = NeonUi.Rect("Debt", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y - 372), new Vector2(900, 18));
        NeonUi.Img(meter, new Color(1, 1, 1, 0.08f), false);
        Bar(meter, 0f, Mathf.Clamp01(debt / 100f), new Color(1f, 0.55f, 0.13f, 0.9f));
        Bar(meter, Mathf.Clamp01(debt / 100f), Mathf.Clamp01(after / 100f), Blood);
        var dl = NeonUi.Label(NeonUi.Rect("DebtLabel", meter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -26), new Vector2(0, 30)),
                              $"DEBT  {debt:0}  →  {Mathf.Min(after, 150f):0} / 100" +
                              (item.corruptionPoints > 0f ? $"      CORRUPTION  +{item.corruptionPoints:0}" : ""), 20, new Color(Ash.r, Ash.g, Ash.b, 0.75f));
        dl.fontStyle = FontStyles.Normal;
        breakWarn = NeonUi.Label(NeonUi.Rect("Break", meter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -62), new Vector2(0, 36)),
                                 after >= 100f ? "THE BREAK WILL FOLLOW" : "", 28, Blood);
        breakWarn.characterSpacing = 14;

        // NOT YET … HOLD TO INJECT
        var no = NeonUi.Rect("NotYet", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-300, 70), new Vector2(340, 96));
        NeonUi.Button(no, "NOT YET", 30, new Color(0.55f, 0.55f, 0.62f), Close);
        var yes = NeonUi.Rect("Hold", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(240, 70), new Vector2(480, 96));
        holdBody = NeonUi.Img(yes, new Color(0.16f, 0.02f, 0.08f, 0.96f));
        NeonStyle.Glassify(holdBody, Bruise);
        NeonStyle.AddRim(yes, Bruise, 3f);
        holdFill = NeonUi.Rect("Fill", yes, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero);
        holdFill.pivot = new Vector2(0, 0.5f);
        NeonUi.Img(holdFill, new Color(Bruise.r, Bruise.g, Bruise.b, 0.75f), false);
        holdLabel = NeonUi.Label(yes, "HOLD TO " + (string.IsNullOrEmpty(item.verb) ? "INJECT" : item.verb.ToUpperInvariant()), 32, Color.white);
        holdLabel.characterSpacing = 8;
        var trigger = yes.gameObject.AddComponent<EventTrigger>();
        Add(trigger, EventTriggerType.PointerDown, () => { holding = true; });
        Add(trigger, EventTriggerType.PointerUp, () => { holding = false; });
        Add(trigger, EventTriggerType.PointerExit, () => { holding = false; });

        var quote = NeonUi.Label(NeonUi.Rect("Quote", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(1400, 30)),
                                 "\"I regret approximately fifteen percent of it.\"   — DR. ROT, stage three, self-administered", 18,
                                 new Color(Ash.r, Ash.g, Ash.b, 0.4f));
        quote.fontStyle = FontStyles.Italic;

        flash = NeonUi.Img(NeonUi.Fill("Flash", root), new Color(1f, 0.85f, 1f, 0f), false);

        // a slow heart and a low, sour drone
        heart = gameObject.AddComponent<AudioSource>();
        heart.clip = MakeHeartbeat(); heart.loop = true; heart.spatialBlend = 0f; heart.volume = 0.75f * Sfx.Volume; heart.Play();
        drone = gameObject.AddComponent<AudioSource>();
        drone.clip = MakeDrone(6f); drone.loop = true; drone.spatialBlend = 0f; drone.volume = 0.32f * Sfx.Volume; drone.Play();
        StartCoroutine(TypeOut());
    }

    static void Bar(RectTransform meter, float from, float to, Color c)
    {
        if (to <= from) return;
        var r = NeonUi.Rect("Seg", meter, new Vector2(from, 0), new Vector2(to, 1), Vector2.zero, Vector2.zero);
        NeonUi.Img(r, c, false);
    }

    static void Add(EventTrigger t, EventTriggerType type, Action a)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(_ => a());
        t.triggers.Add(e);
    }

    IEnumerator TypeOut()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        body.ForceMeshUpdate();
        int total = body.textInfo.characterCount;
        float shown = 0f;
        while (shown < total && !typed)
        {
            shown += Time.unscaledDeltaTime * 42f;
            body.maxVisibleCharacters = Mathf.FloorToInt(shown);
            yield return null;
        }
        body.maxVisibleCharacters = 99999;
        typed = true;
    }

    // ── the heartbeat drives everything ─────────────────────────────────────
    void Update()
    {
        float t = Time.unscaledTime - opened;
        if (group != null && !done) group.alpha = Mathf.Clamp01(t / 0.7f);
        if (holding && !typed) typed = true;   // holding skips the typing

        // hold to confirm: fills over HoldSeconds, drains twice as fast when let go
        hold = Mathf.Clamp(hold + (holding ? Time.unscaledDeltaTime / HoldSeconds : -Time.unscaledDeltaTime * 2f / HoldSeconds), 0f, 1f);
        if (holdFill != null) holdFill.anchorMax = new Vector2(hold, 1f);
        if (heart != null) heart.pitch = Mathf.Lerp(1f, 1.75f, hold);
        if (drone != null) drone.pitch = Mathf.Lerp(1f, 1.25f, hold);

        // heartbeat pulse: lub-dub, then a long, empty pause
        float bpm = Mathf.Lerp(52f, 92f, hold);
        float beat = (t * bpm / 60f) % 1f;
        float pulse = Mathf.Exp(-Mathf.Pow((beat - 0.05f) / 0.05f, 2f)) + 0.7f * Mathf.Exp(-Mathf.Pow((beat - 0.22f) / 0.05f, 2f));
        if (veins != null) veins.color = new Color(0.55f, 0.08f, 0.55f, Mathf.Clamp01(t / 2.5f) * (0.35f + 0.45f * pulse + 0.3f * hold));
        if (vignette != null) vignette.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * pulse);
        if (card != null) card.localScale = Vector3.one * (1f + 0.006f * pulse + 0.01f * hold);
        if (holdLabel != null) holdLabel.color = Color.Lerp(Color.white, Color.Lerp(Bruise, Color.white, 0.5f), pulse * 0.5f);
        if (breakWarn != null && breakWarn.text.Length > 0) breakWarn.alpha = 0.45f + 0.55f * pulse;

        // ash drifts down, slowly, forever
        if (motes != null)
            for (int i = 0; i < motes.Length; i++)
            {
                var p = motes[i].anchoredPosition;
                p.y -= moteSpeed[i] * Time.unscaledDeltaTime;
                p.x += Mathf.Sin(t * 0.6f + i) * 6f * Time.unscaledDeltaTime;
                if (p.y < -580f) p.y = 580f;
                motes[i].anchoredPosition = p;
            }

        if (!done && hold >= 1f) StartCoroutine(GoThrough());
        if (!done && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    IEnumerator GoThrough()
    {
        done = true;
        holding = false;
        try { confirm?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        if (heart != null) heart.Stop();
        Sfx.UI("surge_strike", 0.8f, 0.7f);
        Sfx.UI("gen_ult_cast", 0.6f, 0.55f);
        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.unscaledDeltaTime;
            if (flash != null) flash.color = new Color(0.85f, 0.35f, 1f, Mathf.Clamp01(1f - Mathf.Abs(t - 0.15f) / 0.75f) * 0.85f);
            if (group != null) group.alpha = Mathf.Clamp01(1.4f - t * 1.6f);
            if (drone != null) drone.volume = Mathf.Max(0f, drone.volume - Time.unscaledDeltaTime * 0.5f);
            yield return null;
        }
        Destroy(gameObject);
    }

    void Close()
    {
        if (done) return;
        done = true;
        StartCoroutine(FadeOut());
    }

    IEnumerator FadeOut()
    {
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            if (group != null) group.alpha = 1f - t / 0.35f;
            if (heart != null) heart.volume *= 0.9f;
            if (drone != null) drone.volume *= 0.9f;
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnDestroy() { if (open == this) open = null; }

    // ── generated art + sound (no files needed) ──────────────────────────────
    static Texture2D vignetteTex, veinTex;

    static Texture2D VignetteTex()
    {
        if (vignetteTex != null) return vignetteTex;
        const int S = 256;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x - S / 2f) / (S / 2f), dy = (y - S / 2f) / (S / 2f);
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.8f + dy * dy) - 0.35f) / 0.75f;
                float a = Mathf.SmoothStep(0f, 1f, d);
                px[y * S + x] = new Color(0.32f, 0.02f, 0.2f, a * 0.85f);
            }
        vignetteTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        vignetteTex.SetPixels32(px); vignetteTex.Apply();
        return vignetteTex;
    }

    /// <summary>Branching veins growing in from the screen edges (white; the Image tints and pulses them).</summary>
    const int VS = 512;
    static Texture2D VeinTex()
    {
        if (veinTex != null) return veinTex;
        var a = new float[VS * VS];
        var rng = new System.Random(1337);
        for (int k = 0; k < 22; k++)
        {
            int side = k % 4;
            float u = (float)rng.NextDouble() * VS;
            float x = side == 0 ? 0 : side == 1 ? VS - 1 : u, y = side == 2 ? 0 : side == 3 ? VS - 1 : u;
            float ang = side == 0 ? 0f : side == 1 ? Mathf.PI : side == 2 ? Mathf.PI / 2f : -Mathf.PI / 2f;
            Grow(a, rng, x, y, ang + (float)(rng.NextDouble() - 0.5) * 0.8f, 3.2f, 70 + rng.Next(60), 3);
        }
        var px = new Color32[VS * VS];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, a[i]);
        veinTex = new Texture2D(VS, VS, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        veinTex.SetPixels32(px); veinTex.Apply();
        return veinTex;
    }

    static void Stamp(float[] a, float x, float y, float r, float k)
    {
        int x0 = Mathf.Max(0, (int)(x - r - 1)), x1 = Mathf.Min(VS - 1, (int)(x + r + 1));
        int y0 = Mathf.Max(0, (int)(y - r - 1)), y1 = Mathf.Min(VS - 1, (int)(y + r + 1));
        for (int yy = y0; yy <= y1; yy++)
            for (int xx = x0; xx <= x1; xx++)
            {
                float d = Mathf.Sqrt((xx - x) * (xx - x) + (yy - y) * (yy - y));
                float v = Mathf.Clamp01(1f - d / Mathf.Max(0.6f, r)) * k;
                if (v > a[yy * VS + xx]) a[yy * VS + xx] = v;
            }
    }

    static void Grow(float[] a, System.Random rng, float x, float y, float ang, float width, int steps, int depth)
    {
        for (int i = 0; i < steps; i++)
        {
            ang += (float)(rng.NextDouble() - 0.5) * 0.5f;
            x += Mathf.Cos(ang) * 2.2f; y += Mathf.Sin(ang) * 2.2f;
            if (x < 0 || y < 0 || x >= VS || y >= VS) return;
            float w = width * (1f - i / (float)steps);
            Stamp(a, x, y, w, 0.55f + 0.45f * (1f - i / (float)steps));
            if (depth > 0 && rng.NextDouble() < 0.035)
                Grow(a, rng, x, y, ang + (rng.NextDouble() < 0.5 ? 0.7f : -0.7f), w * 0.7f, steps / 2, depth - 1);
        }
    }

    /// <summary>Lub-dub. Low, soft thumps (one second at 22 kHz; the pitch speeds it up).</summary>
    static AudioClip MakeHeartbeat()
    {
        const int rate = 22050;
        int n = rate * 115 / 100;   // 52 bpm
        var d = new float[n];
        Thump(d, rate, 0.02f, 0.9f, 52f);
        Thump(d, rate, 0.27f, 0.6f, 46f);
        var clip = AudioClip.Create("StrikeHeart", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    static void Thump(float[] d, int rate, float at, float amp, float freq)
    {
        int s0 = (int)(at * rate);
        for (int i = 0; i < (int)(0.22f * rate) && s0 + i < d.Length; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 22f) * Mathf.Clamp01(t * 400f);
            d[s0 + i] += amp * env * Mathf.Sin(2f * Mathf.PI * freq * t * (1f - t * 1.2f));
        }
    }

    /// <summary>A low drone that beats against itself: sorrowful, unresolved.</summary>
    static AudioClip MakeDrone(float seconds)
    {
        const int rate = 22050;
        int n = Mathf.CeilToInt(seconds * rate);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float v = 0.32f * Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.22f * Mathf.Sin(2f * Mathf.PI * 55.5f * t)
                    + 0.12f * Mathf.Sin(2f * Mathf.PI * 65.5f * t)      // a minor third on top (whole cycles per loop: no click)
                    + 0.06f * Mathf.Sin(2f * Mathf.PI * 110.5f * t);
            d[i] = v * 0.6f;
        }
        var clip = AudioClip.Create("StrikeDrone", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
