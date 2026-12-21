using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;


public class AbilityButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Tooltip("0=Q 1=W 2=E 3=R")]
    public int slot;
    [Tooltip("World distance at full drag")]
    public float maxAimRange = 9f;
    [Tooltip("Screen pixels of drag before it counts as aiming")]
    public float dragDeadzone = 25f;
    public RectTransform aimIndicator;   // optional small arrow/ring that follows the drag

    private Vector2 pressPos;
    private Vector2 dragVec;
    private bool    aiming;

    /// <summary>How many times a drag-aimed cast was released (the tutorial's aiming lesson).</summary>
    public static int AimedReleases;

    public void OnPointerDown(PointerEventData e)
    {
        pressPos = e.position; dragVec = Vector2.zero; aiming = false;
        NeonZap.Fire((RectTransform)transform, slot == 3 ? new Color(1f, 0.84f, 0f) : NeonStyle.Cyan, 0.85f);
    }

    public void OnDrag(PointerEventData e)
    {
        dragVec = e.position - pressPos;
        aiming  = dragVec.magnitude > dragDeadzone;
        if (aimIndicator != null) aimIndicator.anchoredPosition = Vector2.ClampMagnitude(dragVec, 120f);
        var hc = LocalHero.Controller;
        if (aiming && hc != null)
        {
            Vector3 at = AimPoint(hc, out bool locked);
            AimMarker.Show(hc.transform.position, at, maxAimRange, locked);
        }
        else AimMarker.Hide();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (aimIndicator != null) aimIndicator.anchoredPosition = Vector2.zero;
        AimMarker.Hide();
        var hc = LocalHero.Controller;
        if (hc == null) return;

        if (!aiming) { hc.OnAbilityButtonPressed(slot); return; }
        AimedReleases++;
        hc.CastAbilityAt(slot, AimPoint(hc, out _));
    }

    /// <summary>The dragged aim point on the floor; snaps onto an enemy champion within 2.5 m of it.</summary>
    Vector3 AimPoint(HeroController hc, out bool locked)
    {
        // Drag direction is screen-space; rotate it into the camera's ground plane
        Camera cam = Camera.main;
        Vector3 fwd   = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.transform.right,   Vector3.up).normalized : Vector3.right;
        float   t     = Mathf.Clamp01(dragVec.magnitude / 180f);
        Vector3 dir   = (right * dragVec.x + fwd * dragVec.y).normalized;
        Vector3 at    = hc.transform.position + dir * Mathf.Lerp(2f, maxAimRange, t);
        var me = hc.GetComponent<BaseHero>();
        var snap = me != null ? Targeting.FindTarget(at, 2.5f, me.Team, me, TargetKind.Hero) : null;
        locked = snap != null && snap.TargetTransform != null &&
                 Vector3.Distance(snap.TargetTransform.position, hc.transform.position) <= maxAimRange + 1f;
        return locked ? snap.TargetTransform.position : at;
    }

    void OnDisable() => AimMarker.Hide();
}
