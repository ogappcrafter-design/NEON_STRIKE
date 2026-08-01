// Assets/Scripts/Mobile/VirtualJoystick.cs
// Neon Strike — VIRTUAL JOYSTICK (mobile movement stick)
//
// Standard mobile-MOBA left-thumb stick. Drag anywhere inside the stick's
// touch zone to steer; the knob clamps to a radius and reports a normalized
// Vector2 in `Value` (magnitude 0..1). Release snaps back to centre.
//
// Two modes, matching what shipped mobile MOBAs do:
//   Fixed    — the ring stays put (predictable, good for a marked thumb zone).
//   Floating — the ring re-centres wherever the thumb lands (forgiving, the
//              default in most mobile MOBAs because thumbs never land exactly).
//
// Setup (see docs/MOBILE_SETUP.md):
//   Canvas ▸ TouchZone (Image, alpha 0, stretched over the lower-left quadrant)
//     └ Ring (Image)  └ Knob (Image)
//   Put this on TouchZone and assign ring + knob.
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform))]
public class VirtualJoystick : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    public enum Mode { Fixed, Floating }

    [Header("Refs")]
    public RectTransform ring;          // the outer ring graphic
    public RectTransform knob;          // the draggable knob

    [Header("Behaviour")]
    public Mode mode = Mode.Floating;
    [Tooltip("Knob travel radius in canvas units.")]
    public float radius = 110f;
    [Tooltip("Below this magnitude the stick reads as centred (thumb noise).")]
    [Range(0f, 0.5f)] public float deadZone = 0.12f;
    [Tooltip("Hide the ring/knob until the thumb touches down (floating mode).")]
    public bool hideWhenIdle = true;

    /// <summary>Normalized stick vector, magnitude 0..1. Zero when released.</summary>
    public Vector2 Value { get; private set; }
    /// <summary>True while a thumb is on the stick.</summary>
    public bool IsHeld { get; private set; }

    private RectTransform self;
    private Canvas canvas;
    private Vector2 ringHome;

    void Awake()
    {
        self = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        if (ring != null) ringHome = ring.anchoredPosition;
        SetVisible(!hideWhenIdle || mode == Mode.Fixed);
    }

    public void OnPointerDown(PointerEventData e)
    {
        IsHeld = true;
        if (mode == Mode.Floating && ring != null &&
            ScreenToLocal(e, out var local))
            ring.anchoredPosition = local;      // re-centre under the thumb
        SetVisible(true);
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (!IsHeld || ring == null) return;
        if (!ScreenToLocal(e, out var local)) return;

        Vector2 delta = local - ring.anchoredPosition;
        Vector2 clamped = Vector2.ClampMagnitude(delta, radius);
        if (knob != null) knob.anchoredPosition = ring.anchoredPosition + clamped;

        Vector2 v = radius > 0f ? clamped / radius : Vector2.zero;
        Value = v.magnitude < deadZone ? Vector2.zero : v;
    }

    public void OnPointerUp(PointerEventData e)
    {
        IsHeld = false;
        Value = Vector2.zero;
        if (ring != null) ring.anchoredPosition = ringHome;
        if (knob != null) knob.anchoredPosition = ringHome;
        if (hideWhenIdle && mode == Mode.Floating) SetVisible(false);
    }

    private bool ScreenToLocal(PointerEventData e, out Vector2 local)
    {
        // Overlay canvases pass a null camera by design; ScreenPointToLocalPointInRectangle
        // expects that, so resolve the right one rather than always using e.pressEventCamera.
        Camera cam = (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            ? null : e.pressEventCamera;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            self, e.position, cam, out local);
    }

    private void SetVisible(bool on)
    {
        if (ring != null) ring.gameObject.SetActive(on);
        if (knob != null) knob.gameObject.SetActive(on);
    }
}
