using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Buttons squash under your thumb, spring back with a little overshoot,
/// and crackle with neon lightning in their own rim colour when tapped.
/// </summary>
public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
{
    Vector3 baseScale = Vector3.one;
    float target = 1f, current = 1f, velocity;
    bool held;

    void Awake() => baseScale = transform.localScale;
    void OnDisable() { held = false; current = target = 1f; velocity = 0f; transform.localScale = baseScale; }

    public void OnPointerDown(PointerEventData e) { held = true; target = 0.92f; }
    public void OnPointerUp(PointerEventData e) { if (!held) return; held = false; target = 1f; velocity += 3.2f; }   // kick for overshoot
    public void OnPointerExit(PointerEventData e) { held = false; target = 1f; }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.dragging) return;
        NeonZap.Fire((RectTransform)transform, Accent(), 1f);
    }

    Color Accent()
    {
        // Strongest-coloured rim on this control decides the lightning colour
        Color best = NeonStyle.Cyan; float bestSat = 0.15f;
        foreach (var img in GetComponentsInChildren<Image>(true))
        {
            if (img.gameObject.name != "Rim" || img.transform.parent != transform) continue;
            Color.RGBToHSV(img.color, out _, out float s, out float v);
            if (s * v > bestSat) { bestSat = s * v; best = img.color; best.a = 1f; }
        }
        return best;
    }

    void Update()
    {
        // Critically-underdamped spring: quick squash, bouncy release
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        velocity += ((target - current) * 520f - velocity * 22f) * dt;
        current += velocity * dt;
        if (!held && Mathf.Abs(current - 1f) < 0.0005f && Mathf.Abs(velocity) < 0.001f) { current = 1f; velocity = 0f; }
        transform.localScale = baseScale * current;
    }
}
