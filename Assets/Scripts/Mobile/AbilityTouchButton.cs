// Assets/Scripts/Mobile/AbilityTouchButton.cs
// Neon Strike — ABILITY TOUCH BUTTON (drag-to-aim casting)
//
// The mobile casting model shipped MOBAs converged on:
//   • Quick tap            → cast at the auto-acquired target (or straight ahead)
//   • Press-and-drag       → an aim indicator follows the thumb; release casts
//   • Drag back onto the   → cancels the cast (no wasted cooldown, the single
//     button / cancel zone     most-requested mobile MOBA affordance)
//
// The thumb offset from the button maps to a direction + distance from the hero,
// clamped to the ability's range — so a small thumb travel covers the full cast
// range without the player needing to touch the actual world position.
//
// Cooldown//ready state is read from BaseHero.GetCooldownRatio(slot), the same
// uniform surface the desktop AbilityBar uses.
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class AbilityTouchButton : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [Header("Binding")]
    [Tooltip("0=Q 1=W 2=E 3=R")]
    [Range(0, 3)] public int slot;
    [Tooltip("Left empty, resolves to the local player's hero at runtime.")]
    public BaseHero hero;

    [Header("Visuals")]
    public Image cooldownSweep;         // radial fill, 1 = fully on cooldown
    public CanvasGroup canvasGroup;     // dimmed while unavailable
    public GameObject aimIndicator;     // world-space indicator, enabled while aiming

    [Header("Aiming")]
    [Tooltip("Max cast distance in world units. Matches the ability's range.")]
    public float castRange = 7f;
    [Tooltip("Thumb travel (canvas units) that maps to full cast range.")]
    public float fullRangeDrag = 140f;
    [Tooltip("Drag shorter than this counts as a tap (auto-target cast).")]
    public float tapThreshold = 18f;
    [Tooltip("Dragging back inside this radius of the button cancels the cast.")]
    public float cancelRadius = 34f;

    private RectTransform self;
    private Canvas canvas;
    private Vector2 pressPos;
    private Vector2 dragVec;
    private bool aiming;
    private bool cancelled;

    void Awake()
    {
        self = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        ShowIndicator(false);
    }

    void Update()
    {
        if (hero == null) { hero = FindLocalHero(); if (hero == null) return; }

        float cd = hero.GetCooldownRatio(slot);
        if (cooldownSweep != null) cooldownSweep.fillAmount = cd;
        if (canvasGroup != null)
            canvasGroup.alpha = (cd > 0f || hero.isDead.Value) ? 0.45f : 1f;
    }

    // ── Touch handling ───────────────────────────────────────────────────────
    public void OnPointerDown(PointerEventData e)
    {
        if (!Castable()) return;
        pressPos = e.position;
        dragVec = Vector2.zero;
        aiming = true;
        cancelled = false;
        ShowIndicator(true);
        UpdateIndicator();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!aiming) return;
        dragVec = e.position - pressPos;
        // Pulling the thumb back onto the button aborts the cast.
        cancelled = dragVec.magnitude <= cancelRadius && dragVec.magnitude > tapThreshold;
        UpdateIndicator();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!aiming) return;
        aiming = false;
        ShowIndicator(false);
        if (!Castable()) return;

        float travel = dragVec.magnitude;
        if (cancelled) return;                       // deliberate cancel — no cooldown burned

        Vector3 point = travel <= tapThreshold
            ? AutoTargetPoint()                       // quick tap
            : AimPoint(dragVec);                      // dragged aim

        hero.CastAbility(slot, point);
    }

    // ── Aim maths ────────────────────────────────────────────────────────────

    /// <summary>Map a screen-space thumb offset to a world point around the hero.</summary>
    private Vector3 AimPoint(Vector2 drag)
    {
        // Screen up/right → camera-relative forward/right, flattened to the ground
        // plane, so aiming matches what the player sees regardless of camera yaw.
        Camera cam = Camera.main;
        Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
        Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up) : Vector3.right;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize(); right.Normalize();

        float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
        float t = Mathf.Clamp01(drag.magnitude / (fullRangeDrag * scale));
        Vector3 dir = (right * drag.x + fwd * drag.y).normalized;
        return hero.transform.position + dir * (castRange * t);
    }

    /// <summary>Quick-tap cast: aim at the auto-acquired hostile, else straight ahead.</summary>
    private Vector3 AutoTargetPoint()
    {
        var t = TargetSelector.Find(hero.transform.position, castRange, hero.Team);
        return t != null
            ? t.Transform.position
            : hero.transform.position + hero.transform.forward * (castRange * 0.6f);
    }

    private void UpdateIndicator()
    {
        if (aimIndicator == null) return;
        Vector3 p = dragVec.magnitude <= tapThreshold ? AutoTargetPoint() : AimPoint(dragVec);
        aimIndicator.transform.position = p;
        // Point the indicator away from the hero so cones/lines read correctly.
        Vector3 d = p - hero.transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.001f)
            aimIndicator.transform.rotation = Quaternion.LookRotation(d);
        // Tint/flag the cancel state for the shader or a child renderer to react to.
        aimIndicator.SetActive(!cancelled);
    }

    private void ShowIndicator(bool on)
    {
        if (aimIndicator != null) aimIndicator.SetActive(on);
    }

    private bool Castable()
        => hero != null && !hero.isDead.Value && hero.IsOwner && hero.GetCooldownRatio(slot) <= 0f;

    private static BaseHero FindLocalHero()
    {
        foreach (var h in Object.FindObjectsOfType<BaseHero>())
            if (h.IsOwner) return h;
        return null;
    }
}
