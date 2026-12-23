using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The living title screen: Kayla's alley with crawling STRIKE, layered rain, ripples, lightning, and now and then a drop
/// or two that hits the glass, bends the picture and slides away (Kayla, Dec 23: "toxic and tempting and RESENTED").
/// The look is in Resources/FrontEnd/TitleCore.cginc; this drives the clock, the drops, the lightning and the ENTER surge.
/// Drawn into a texture capped at 900 lines, so a tall-resolution phone doesn't pay for pixels the art doesn't have.
/// If the shader can't run on a device, the plain art shows instead.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class TitleGlass : MonoBehaviour
{
    const int MaxDrops = 8, MaxLines = 900;

    class Drop
    {
        public float x, y, r, seed, age, v, top, cling, gone, nextV, stick;
        public bool runs;
    }

    /// <summary>0 = calm, 1 = the STRIKE flares (pressing ENTER).</summary>
    public float Surge { get; set; }
    public bool Live => mat != null;

    RawImage view; Material mat; RenderTexture rt;
    readonly List<Drop> drops = new List<Drop>();
    readonly Vector4[] a = new Vector4[MaxDrops], b = new Vector4[MaxDrops];
    float clock, nextDrop = 1.6f, strikeAt = -10f;

    static readonly int ClockId = Shader.PropertyToID("_Clock"), AspectId = Shader.PropertyToID("_Aspect"), FlashId = Shader.PropertyToID("_Flash"),
                        SurgeId = Shader.PropertyToID("_Surge"), FadeId = Shader.PropertyToID("_Fade"), PanId = Shader.PropertyToID("_Pan"),
                        AId = Shader.PropertyToID("_DropA"), BId = Shader.PropertyToID("_DropB");

    void Awake()
    {
        view = GetComponent<RawImage>();
        view.raycastTarget = false;
        var shader = Resources.Load<Shader>("FrontEnd/TitleAlley");
        var art = Resources.Load<Texture2D>("FrontEnd/title_full");
        var mask = Resources.Load<Texture2D>("FrontEnd/title_mask");
        var side = Resources.Load<Texture2D>("FrontEnd/title_side");
        var noise = Resources.Load<Texture2D>("FrontEnd/title_noise");
        if (shader == null || !shader.isSupported || art == null || mask == null || side == null || noise == null)
        {
            Debug.LogWarning($"[FrontEnd] Title effect off: shader={(shader != null ? shader.isSupported.ToString() : "missing")} art={art != null} mask={mask != null} side={side != null} noise={noise != null}");
            view.texture = art;
            var fit = gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 0.5625f;
            return;
        }
        art.wrapMode = mask.wrapMode = side.wrapMode = TextureWrapMode.Clamp;
        noise.wrapMode = TextureWrapMode.Repeat;
        mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetTexture("_MainTex", art);
        mat.SetTexture("_Mask", mask);
        mat.SetTexture("_Bg", side);
        mat.SetTexture("_Noise", noise);
    }

    void OnEnable() { if (mat != null) Render(); }

    void OnDestroy()
    {
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (mat != null) Destroy(mat);
    }

    /// <summary>One bolt: a hard blink, then a longer glow.</summary>
    public void Lightning() { strikeAt = clock; }

    void LateUpdate()
    {
        if (mat == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        clock += dt;

        if (clock >= nextDrop)
        {
            if (drops.Count < MaxDrops) drops.Add(NewDrop());
            nextDrop = clock + (Random.value < 0.3f ? Random.Range(0.12f, 0.5f) : Random.Range(2.2f, 6f));   // now and then, sometimes a pair
        }
        for (int i = drops.Count - 1; i >= 0; i--) { Step(drops[i], dt); if (drops[i].gone >= 1f) drops.RemoveAt(i); }
        Render();
    }

    float Aspect => rt != null ? (float)rt.width / rt.height : Mathf.Max(0.5f, (float)Screen.width / Mathf.Max(1, Screen.height));

    Drop NewDrop()
    {
        var d = new Drop { x = Random.Range(-0.46f, 0.46f) * Aspect, y = Random.Range(-0.12f, 0.44f), r = Random.Range(0.011f, 0.027f),
                           seed = Random.value, cling = Random.Range(0.5f, 2.4f) };
        d.runs = d.r > 0.017f; d.top = d.y;
        return d;
    }

    // Hits, clings and trembles; the heavy ones let go and run in fits and starts, thinning as they leave water behind
    static void Step(Drop d, float dt)
    {
        d.age += dt;
        if (d.runs && d.age > d.cling)
        {
            d.stick -= dt;
            if (d.stick <= 0f)
            {
                d.stick = Random.Range(0.15f, 0.6f);
                float k = Random.value;
                d.nextV = k < 0.25f ? 0.02f : k < 0.5f ? 0.10f : k < 0.75f ? 0.22f : 0.34f;
            }
            d.v += (d.nextV - d.v) * Mathf.Min(1f, dt * 5f);
            d.y -= d.v * dt;
            d.r = Mathf.Max(0.009f, d.r - d.v * dt * 0.012f);
        }
        if (d.y < -0.6f || d.age > d.cling + (d.runs ? 3.6f : 1.6f)) d.gone += dt / 1.3f;
    }

    void Render()
    {
        // Same shape as the screen area, no more than 900 lines
        var rect = ((RectTransform)transform).rect;
        float asp = rect.height > 1f ? rect.width / rect.height : (float)Screen.width / Mathf.Max(1, Screen.height);
        int h = Mathf.Clamp(Screen.height, 360, MaxLines), w = Mathf.Max(16, Mathf.RoundToInt(h * asp));
        if (rt == null || rt.width != w || rt.height != h || !rt.IsCreated())
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "TitleGlass", useMipMap = false, filterMode = FilterMode.Bilinear };
            rt.Create();
            view.texture = rt;
        }

        for (int i = 0; i < MaxDrops; i++)
        {
            if (i >= drops.Count) { a[i] = Vector4.zero; b[i] = new Vector4(0, 0, 1, 0); continue; }
            var d = drops[i];
            float k = d.age / 0.16f, since = d.age - 0.16f;
            float size = k < 1f ? 1.35f * Mathf.Sin(k * 1.9f) : 1f + 0.28f * Mathf.Exp(-since * 9f) * Mathf.Cos(since * 38f);
            a[i] = new Vector4(d.x, d.y, d.r * size, Mathf.Clamp01(1f - d.gone) * Mathf.Min(1f, k));
            b[i] = new Vector4(Mathf.Max(0f, d.top - d.y), d.seed, 1f + Mathf.Min(0.55f, d.v * 2.2f), Mathf.Max(0f, 1f - d.age / 0.22f));
        }
        float s = clock - strikeAt;
        float bolt = s >= 0f && s < 0.12f ? 0.85f * Mathf.Max(0f, 1f - s / 0.10f) : s >= 0.18f && s < 0.7f ? 0.55f * Mathf.Max(0f, 1f - (s - 0.18f) / 0.5f) : 0f;
        float zoom = 1f + 0.035f * (0.5f - 0.5f * Mathf.Cos(clock * 0.25f)) + Surge * 0.14f;

        mat.SetFloat(ClockId, clock + 40f);
        mat.SetFloat(AspectId, asp);
        mat.SetFloat(FlashId, bolt);
        mat.SetFloat(SurgeId, Surge);
        mat.SetFloat(FadeId, 1f);
        mat.SetVector(PanId, new Vector4(Mathf.Sin(clock * 0.17f) * 0.0055f, Mathf.Sin(clock * 0.21f) * 0.0046f, zoom, 0f));
        mat.SetVectorArray(AId, a);
        mat.SetVectorArray(BId, b);
        Graphics.Blit(mat.GetTexture("_MainTex"), rt, mat, 0);
    }
}
