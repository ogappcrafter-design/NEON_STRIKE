// Assets/Scripts/Mobile/MobilePerformance.cs
// Neon Strike — MOBILE PERFORMANCE / DEVICE TIERS
//
// A MOBA has to hold a stable frame rate through a 5v5 teamfight on a phone
// that is also getting hot. Two things matter more than raw graphics quality:
//   1. Pick a tier that suits the device instead of one setting for everyone.
//   2. Degrade *gracefully* when the device throttles, rather than stuttering.
//
// This does both:
//   • Classifies the device into a tier from RAM / GPU / CPU on first run.
//   • Applies target frame rate, resolution scale, shadows, LOD bias, particle
//     budget, and Unity QualitySettings level per tier.
//   • Watches real frame times and steps down a tier when sustained frame time
//     degrades (the practical thermal signal available across Android versions),
//     then recovers when it improves.
//   • Leaves the player an explicit override in Settings — an auto-detected tier
//     is a default, not a verdict.
//
// Put this on a bootstrap object in the first scene (survives loads).
using UnityEngine;

public enum QualityTier { Minimal = 0, Low = 1, Medium = 2, High = 3, Ultra = 4 }

[DefaultExecutionOrder(-500)]
public class MobilePerformance : MonoBehaviour
{
    public static MobilePerformance Instance { get; private set; }

    [Header("Tier")]
    [Tooltip("Auto-detect on first launch. Player overrides win and are saved.")]
    public bool autoDetect = true;
    public QualityTier tier = QualityTier.Medium;

    [Header("Adaptive throttling")]
    [Tooltip("Step down a tier if the average frame time stays this far over budget.")]
    public bool adaptive = true;
    [Range(1.05f, 2f)] public float degradeRatio = 1.25f;
    [Tooltip("Seconds of sustained bad frames before stepping down.")]
    public float degradeAfterSeconds = 6f;
    [Tooltip("Seconds of comfortable frames before stepping back up.")]
    public float recoverAfterSeconds = 30f;

    private const string PrefTier = "ns_quality_tier";
    private const string PrefAuto = "ns_quality_auto";

    private float badTime, goodTime;
    private float frameAccum;
    private int frameCount;
    private QualityTier detectedCeiling = QualityTier.Ultra;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        autoDetect = PlayerPrefs.GetInt(PrefAuto, autoDetect ? 1 : 0) == 1;
        detectedCeiling = DetectTier();
        tier = autoDetect
            ? detectedCeiling
            : (QualityTier)PlayerPrefs.GetInt(PrefTier, (int)detectedCeiling);

        Apply(tier);
    }

    // ── Device classification ────────────────────────────────────────────────
    public static QualityTier DetectTier()
    {
        int ram = SystemInfo.systemMemorySize;          // MB
        int vram = SystemInfo.graphicsMemorySize;       // MB
        int cores = SystemInfo.processorCount;
        int shader = SystemInfo.graphicsShaderLevel;    // 45 = GLES3.1-ish

        // Deliberately conservative: on mobile it is far better to run a stable
        // 60 on Medium than an unstable 45 on High.
        if (ram >= 7500 && cores >= 8 && shader >= 45 && vram >= 2000) return QualityTier.Ultra;
        if (ram >= 5500 && cores >= 8 && shader >= 45)                 return QualityTier.High;
        if (ram >= 3500 && cores >= 6)                                 return QualityTier.Medium;
        if (ram >= 2200)                                               return QualityTier.Low;
        return QualityTier.Minimal;
    }

    // ── Applying a tier ─────────────────────────────────────────────────────
    public void Apply(QualityTier t)
    {
        tier = t;

        // Frame budget. 60 only where the device can actually hold it; capping
        // lower devices at 30 keeps pacing even and the phone cooler.
        int fps = t switch
        {
            QualityTier.Ultra   => 60,
            QualityTier.High    => 60,
            QualityTier.Medium  => 60,
            QualityTier.Low     => 30,
            _                   => 30,
        };
        Application.targetFrameRate = fps;
        QualitySettings.vSyncCount = 0;             // targetFrameRate is ignored with vSync on

        // Render scale: the cheapest large win on bandwidth-bound mobile GPUs.
        float renderScale = t switch
        {
            QualityTier.Ultra   => 1.0f,
            QualityTier.High    => 1.0f,
            QualityTier.Medium  => 0.85f,
            QualityTier.Low     => 0.75f,
            _                   => 0.65f,
        };
        ApplyResolutionScale(renderScale);

        // Shadows / LOD / particles.
        QualitySettings.shadows = t >= QualityTier.High ? ShadowQuality.All
                                : t >= QualityTier.Low  ? ShadowQuality.HardOnly
                                                        : ShadowQuality.Disable;
        QualitySettings.shadowDistance = t switch
        {
            QualityTier.Ultra   => 45f,
            QualityTier.High    => 35f,
            QualityTier.Medium  => 25f,
            _                   => 0f,
        };
        QualitySettings.lodBias = t switch
        {
            QualityTier.Ultra   => 1.6f,
            QualityTier.High    => 1.3f,
            QualityTier.Medium  => 1.0f,
            QualityTier.Low     => 0.8f,
            _                   => 0.6f,
        };
        QualitySettings.skinWeights = t >= QualityTier.High ? SkinWeights.FourBones : SkinWeights.TwoBones;
        QualitySettings.particleRaycastBudget = t switch
        {
            QualityTier.Ultra   => 256,
            QualityTier.High    => 128,
            QualityTier.Medium  => 64,
            _                   => 16,
        };
        // (Unity 2022 LTS name; renamed to globalTextureMipmapLimit in 2023+.)
        QualitySettings.masterTextureLimit = t >= QualityTier.High ? 0 : (t >= QualityTier.Medium ? 1 : 2);
        QualitySettings.anisotropicFiltering = t >= QualityTier.High
            ? AnisotropicFiltering.Enable : AnisotropicFiltering.Disable;

        // Keep the screen awake during a match; phones sleep mid-teamfight otherwise.
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        badTime = goodTime = 0f;
    }

    private void ApplyResolutionScale(float scale)
    {
        // Works without a URP asset reference. If you use URP, also set
        // UniversalRenderPipelineAsset.renderScale — see docs/MOBILE_SETUP.md.
        if (Application.isMobilePlatform && scale < 0.999f)
        {
            int w = Mathf.Max(640, Mathf.RoundToInt(Screen.currentResolution.width * scale));
            int h = Mathf.Max(360, Mathf.RoundToInt(Screen.currentResolution.height * scale));
            Screen.SetResolution(w, h, true);
        }
    }

    // ── Adaptive degrade / recover ──────────────────────────────────────────
    void Update()
    {
        if (!adaptive || !Application.isMobilePlatform) return;

        frameAccum += Time.unscaledDeltaTime;
        frameCount++;
        if (frameAccum < 1f) return;                     // evaluate once a second

        float avg = frameAccum / Mathf.Max(1, frameCount);
        float budget = 1f / Mathf.Max(1, Application.targetFrameRate);
        frameAccum = 0f; frameCount = 0;

        if (avg > budget * degradeRatio)
        {
            badTime += 1f; goodTime = 0f;
            if (badTime >= degradeAfterSeconds && tier > QualityTier.Minimal)
            {
                Apply(tier - 1);
                Debug.Log($"[perf] sustained frame-time overrun — stepping down to {tier}");
            }
        }
        else
        {
            goodTime += 1f; badTime = 0f;
            // Only climb back toward what the device was judged capable of.
            if (goodTime >= recoverAfterSeconds && tier < detectedCeiling)
            {
                Apply(tier + 1);
                Debug.Log($"[perf] frame times recovered — stepping up to {tier}");
            }
        }
    }

    // ── Player-facing settings ──────────────────────────────────────────────
    public void SetTierManual(QualityTier t)
    {
        autoDetect = false;
        PlayerPrefs.SetInt(PrefAuto, 0);
        PlayerPrefs.SetInt(PrefTier, (int)t);
        PlayerPrefs.Save();
        detectedCeiling = t;      // respect the player's ceiling for auto-recovery
        Apply(t);
    }

    public void SetAutoDetect()
    {
        autoDetect = true;
        PlayerPrefs.SetInt(PrefAuto, 1);
        PlayerPrefs.Save();
        detectedCeiling = DetectTier();
        Apply(detectedCeiling);
    }
}
