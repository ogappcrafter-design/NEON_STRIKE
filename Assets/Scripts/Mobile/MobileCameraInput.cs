// Assets/Scripts/Mobile/MobileCameraInput.cs
// Neon Strike — MOBILE CAMERA INPUT
//
// MobaCamera's zoom/pan is mouse-driven (scroll wheel, screen-edge push, WASD),
// none of which exist on a phone. This adds the touch equivalents and feeds them
// into MobaCamera without duplicating its follow logic:
//
//   • Pinch with two fingers      → zoom (adjusts MobaCamera.offset height)
//   • Drag with one finger on the → temporary free-look pan, which springs back
//     open world (not on the HUD)    to the hero after peekReturnDelay
//   • Minimap tap                 → peek at that location (call PeekAt)
//
// Free-look intentionally auto-recentres: on a phone the player's thumbs are
// busy, and a camera that stays where it was dragged gets people killed.
//
// Attach next to MobaCamera on the camera object.
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(MobaCamera))]
public class MobileCameraInput : MonoBehaviour
{
    [Header("Pinch zoom")]
    public bool enablePinchZoom = true;
    [Tooltip("World units of zoom per pixel of pinch travel.")]
    public float pinchSensitivity = 0.02f;

    [Header("Drag peek")]
    public bool enableDragPeek = true;
    [Tooltip("World units panned per pixel dragged.")]
    public float dragSensitivity = 0.035f;
    [Tooltip("How far the camera may stray from the hero.")]
    public float maxPeekDistance = 22f;
    [Tooltip("Seconds after the finger lifts before snapping back to the hero.")]
    public float peekReturnDelay = 1.2f;
    public float peekReturnLerp = 6f;

    private MobaCamera cam;
    private Vector3 peek;              // current pan offset applied to MobaCamera
    private float lastPeekTime;
    private float prevPinchDist;
    private int dragFingerId = -1;

    void Awake() => cam = GetComponent<MobaCamera>();

    void Update()
    {
        if (!Application.isMobilePlatform && Input.touchCount == 0) return;

        if (Input.touchCount >= 2) HandlePinch();
        else if (Input.touchCount == 1) HandleDrag(Input.GetTouch(0));
        else { prevPinchDist = 0f; dragFingerId = -1; }

        ApplyPeek();
    }

    // ── Pinch → zoom ────────────────────────────────────────────────────────
    private void HandlePinch()
    {
        dragFingerId = -1;
        if (!enablePinchZoom) return;

        Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
        // Ignore pinches that start on the HUD (ability buttons, joystick).
        if (IsOverUI(a.fingerId) || IsOverUI(b.fingerId)) return;

        float dist = Vector2.Distance(a.position, b.position);
        if (prevPinchDist <= 0f) { prevPinchDist = dist; return; }

        float delta = dist - prevPinchDist;
        prevPinchDist = dist;

        // Spreading fingers zooms in (lower camera height).
        float h = Mathf.Clamp(cam.offset.y - delta * pinchSensitivity, cam.minHeight, cam.maxHeight);
        float ratio = h / Mathf.Max(0.01f, cam.offset.y);
        cam.offset = new Vector3(cam.offset.x, h, cam.offset.z * ratio);
    }

    // ── Drag → peek ─────────────────────────────────────────────────────────
    private void HandleDrag(Touch t)
    {
        prevPinchDist = 0f;
        if (!enableDragPeek) return;

        if (t.phase == TouchPhase.Began)
        {
            dragFingerId = IsOverUI(t.fingerId) ? -1 : t.fingerId;   // don't fight the HUD
            return;
        }
        if (t.fingerId != dragFingerId || t.phase != TouchPhase.Moved) return;

        // Screen drag → camera-relative ground movement (inverted: drag the world).
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;

        peek += (-right * t.deltaPosition.x - fwd * t.deltaPosition.y) * dragSensitivity;
        peek = Vector3.ClampMagnitude(peek, maxPeekDistance);
        lastPeekTime = Time.time;
    }

    /// <summary>Minimap tap: peek at a world position, then spring back.</summary>
    public void PeekAt(Vector3 worldPoint)
    {
        var hero = HUDUtil.LocalHero();
        if (hero == null) return;
        Vector3 d = worldPoint - hero.transform.position; d.y = 0f;
        peek = Vector3.ClampMagnitude(d, maxPeekDistance);
        lastPeekTime = Time.time;
    }

    /// <summary>Snap straight back to the hero (recentre button).</summary>
    public void Recentre() { peek = Vector3.zero; lastPeekTime = 0f; }

    private void ApplyPeek()
    {
        // Spring back once the player stops dragging.
        if (Time.time - lastPeekTime > peekReturnDelay && peek.sqrMagnitude > 0.0001f)
            peek = Vector3.Lerp(peek, Vector3.zero, peekReturnLerp * Time.deltaTime);

        // MobaCamera only honours a pan offset while unlocked.
        bool peeking = peek.sqrMagnitude > 0.01f;
        cam.lockedToHero = !peeking;
        cam.SetPanOffset(peek);
    }

    private static bool IsOverUI(int fingerId)
        => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
}
