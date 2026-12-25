// Assets/NeonStrike/Scripts/UI/AimMarker.cs
// We Who Remain — where a dragged ability will land, drawn on the floor while you aim.
//
// Dragging an ability button already aimed it, but nothing showed where it would go, so it felt random
// (Kayla, Dec 19). While you drag: a faint circle for the ability's reach round your hero, a line out to the
// aim point and a ring on it. The ring snaps onto an enemy champion near the aim point (aim assist) and turns
// hot pink when it has, so letting go hits them.
using UnityEngine;

public static class AimMarker
{
    static GameObject root;
    static LineRenderer reach, line, ring;
    static readonly Color Aim = new Color(0f, 0.94f, 1f, 0.9f), Locked = new Color(1f, 0.25f, 0.6f, 0.95f);

    static LineRenderer Make(string name, int points, float width, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true; lr.loop = loop; lr.positionCount = points;
        lr.startWidth = lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
        if (sh != null) lr.sharedMaterial = new Material(sh);
        return lr;
    }

    static void Ensure()
    {
        if (root != null) return;
        root = new GameObject("Aim Marker");
        Object.DontDestroyOnLoad(root);
        reach = Make("Reach", 64, 0.06f, true);
        line = Make("Line", 2, 0.12f, false);
        ring = Make("Ring", 40, 0.1f, true);
    }

    static void Circle(LineRenderer lr, Vector3 c, float r)
    {
        int n = lr.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            lr.SetPosition(i, c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
    }

    /// <summary>Show the marker for a cast from <paramref name="hero"/> to <paramref name="target"/>.</summary>
    public static void Show(Vector3 hero, Vector3 target, float maxRange, bool locked)
    {
        Ensure();
        root.SetActive(true);
        float y = hero.y - 0.94f;   // the hero's feet (controller centre is 1 m up), just above the floor
        Vector3 feet = new Vector3(hero.x, y, hero.z), at = new Vector3(target.x, y, target.z);
        Color c = locked ? Locked : Aim;
        reach.startColor = reach.endColor = new Color(c.r, c.g, c.b, 0.22f);
        line.startColor = new Color(c.r, c.g, c.b, 0.15f); line.endColor = c;
        ring.startColor = ring.endColor = c;
        Circle(reach, feet, maxRange);
        line.SetPosition(0, feet); line.SetPosition(1, at);
        Circle(ring, at, locked ? 1.2f : 0.9f);
    }

    public static void Hide()
    {
        if (root != null) root.SetActive(false);
    }
}
