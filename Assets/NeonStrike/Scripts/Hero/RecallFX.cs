using System.Collections;
using UnityEngine;

/// <summary>
/// What everyone sees while a hero recalls: a glowing rune ring on the floor,
/// a pulse ring closing in as the channel fills, a pillar of light and rising
/// sparks in the team colour. On arrival: a burst where they left and where they land.
/// </summary>
public class RecallFX : MonoBehaviour
{
    const int Segs = 56;
    static Material lineMat;

    BaseHero hero;
    GameObject root;
    LineRenderer ring, pulse, pillar;
    ParticleSystem sparks;
    bool wasRecalling;

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        if (hero != null) hero.RecallCompleted += OnCompleted;
    }

    void OnDestroy()
    {
        if (hero != null) hero.RecallCompleted -= OnCompleted;
        if (root != null) Destroy(root);
    }

    Color TeamColor => hero != null && hero.Team == NeonTeam.Architecture ? new Color(0.15f, 0.75f, 1f) : new Color(0.8f, 0.2f, 1f);

    static Material sparkMat;

    /// <summary>Lines: white with a soft edge across their width (u along the line stays solid).</summary>
    static Material Mat()
    {
        if (lineMat != null) return lineMat;
        var tex = new Texture2D(2, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftStrip" };
        for (int y = 0; y < 32; y++)
        {
            float v = (y + 0.5f) / 32f * 2f - 1f;
            float a = Mathf.Exp(-v * v * 3.5f);
            tex.SetPixel(0, y, new Color(1, 1, 1, a)); tex.SetPixel(1, y, new Color(1, 1, 1, a));
        }
        tex.Apply(false, true);
        lineMat = new Material(Shader.Find("Sprites/Default")) { name = "RecallFX", mainTexture = tex };
        return lineMat;
    }

    static Material SparkMat()
    {
        if (sparkMat != null) return sparkMat;
        sparkMat = new Material(Shader.Find("Sprites/Default")) { name = "RecallSparks", mainTexture = NeonStyle.SoftDot.texture };
        return sparkMat;
    }

    void Build()
    {
        root = new GameObject("RecallFX");
        ring   = Line("Ring", 0.14f, true);
        pulse  = Line("Pulse", 0.1f, true);
        pillar = Line("Pillar", 1.4f, false);
        pillar.positionCount = 2;
        pillar.numCapVertices = 4;

        var ps = new GameObject("Sparks").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root.transform, false);
        ps.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.startLifetime = 1.1f; main.startSpeed = 2.4f; main.startSize = 0.18f;
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 120;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 1.1f;
        var em = ps.emission; em.rateOverTime = 36f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = SparkMat();
        sparks = ps;
        root.SetActive(false);
    }

    LineRenderer Line(string name, float width, bool loop)
    {
        var lr = new GameObject(name).AddComponent<LineRenderer>();
        lr.transform.SetParent(root.transform, false);
        lr.sharedMaterial = Mat();
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.widthMultiplier = width;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        if (loop) lr.positionCount = Segs;
        return lr;
    }

    static void Circle(LineRenderer lr, float radius, float y)
    {
        for (int i = 0; i < Segs; i++)
        {
            float a = i * Mathf.PI * 2f / Segs;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
        }
    }

    void LateUpdate()
    {
        if (hero == null || !hero.IsSpawned) return;
        bool on = hero.recalling.Value && !hero.IsDead;
        if (on && root == null) Build();
        if (root == null) return;

        if (on != wasRecalling)
        {
            root.SetActive(on);
            if (on) { var m = sparks.main; m.startColor = TeamColor; sparks.Play(); }
            else sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wasRecalling = on;
        }
        if (!on) return;

        root.transform.position = transform.position;
        float p = hero.RecallProgress, t = Time.time;
        Color c = TeamColor;

        Circle(ring, 1.35f, 0.06f);
        ring.startColor = ring.endColor = new Color(c.r, c.g, c.b, 0.65f + 0.35f * Mathf.Sin(t * 8f));
        ring.transform.localRotation = Quaternion.Euler(0, t * 60f, 0);

        float pr = Mathf.Lerp(2.6f, 0.25f, Mathf.Repeat(t * 0.9f, 1f));
        Circle(pulse, pr, 0.08f);
        pulse.startColor = pulse.endColor = new Color(1f, 1f, 1f, 0.5f * (1f - pr / 2.6f) + 0.15f);

        float h = Mathf.Lerp(1.2f, 4.5f, p);
        pillar.SetPosition(0, new Vector3(0, 0.05f, 0));
        pillar.SetPosition(1, new Vector3(0, h, 0));
        pillar.widthMultiplier = Mathf.Lerp(0.6f, 1.6f, p) * (0.9f + 0.1f * Mathf.Sin(t * 14f));
        pillar.startColor = new Color(c.r, c.g, c.b, Mathf.Lerp(0.25f, 0.7f, p));
        pillar.endColor = new Color(1f, 1f, 1f, 0f);
    }

    void OnCompleted(Vector3 from, Vector3 to)
    {
        StartCoroutine(Burst(from));
        StartCoroutine(Burst(to));
    }

    IEnumerator Burst(Vector3 at)
    {
        var go = new GameObject("RecallBurst");
        go.transform.position = at;
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = Mat(); lr.useWorldSpace = false; lr.loop = true; lr.positionCount = Segs;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var beam = new GameObject("Beam").AddComponent<LineRenderer>();
        beam.transform.SetParent(go.transform, false);
        beam.sharedMaterial = Mat(); beam.useWorldSpace = false; beam.positionCount = 2;
        beam.SetPosition(0, Vector3.zero); beam.SetPosition(1, Vector3.up * 9f);
        Color c = TeamColor;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.45f)
        {
            float e = 1f - (1f - k) * (1f - k);
            Circle(lr, Mathf.Lerp(0.4f, 3.6f, e), 0.1f);
            lr.widthMultiplier = Mathf.Lerp(0.5f, 0.05f, e);
            lr.startColor = lr.endColor = new Color(c.r, c.g, c.b, 1f - k);
            beam.widthMultiplier = Mathf.Lerp(2.2f, 0f, e);
            beam.startColor = new Color(1f, 1f, 1f, 1f - k); beam.endColor = new Color(c.r, c.g, c.b, 0f);
            yield return null;
        }
        Destroy(go);
    }
}
