// Assets/NeonStrike/Scripts/UI/TouchControls.cs
// Neon Strike — mobile MOBA buttons that talk to YOUR hero (found at runtime).
//
// AbilityButton: TAP = quick-cast (auto-aims nearest enemy hero).
//                DRAG = aim; release to cast where you aimed. Drag back to center to cancel.
// AttackButton:  HOLD = keep basic-attacking the best target in range.

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;

public static class LocalHero
{
    private static HeroController cached;
    public static HeroController Controller
    {
        get
        {
            if (cached != null) return cached;
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.LocalClient == null || nm.LocalClient.PlayerObject == null) return null;
            cached = nm.LocalClient.PlayerObject.GetComponent<HeroController>();
            return cached;
        }
    }
}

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

    public void OnPointerDown(PointerEventData e) { pressPos = e.position; dragVec = Vector2.zero; aiming = false; }

    public void OnDrag(PointerEventData e)
    {
        dragVec = e.position - pressPos;
        aiming  = dragVec.magnitude > dragDeadzone;
        if (aimIndicator != null) aimIndicator.anchoredPosition = Vector2.ClampMagnitude(dragVec, 120f);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (aimIndicator != null) aimIndicator.anchoredPosition = Vector2.zero;
        var hc = LocalHero.Controller;
        if (hc == null) return;

        if (!aiming) { hc.OnAbilityButtonPressed(slot); return; }

        // Drag direction is screen-space; rotate it into the camera's ground plane
        Camera cam = Camera.main;
        Vector3 fwd   = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.transform.right,   Vector3.up).normalized : Vector3.right;
        float   t     = Mathf.Clamp01(dragVec.magnitude / 180f);
        Vector3 dir   = (right * dragVec.x + fwd * dragVec.y).normalized;
        hc.CastAbilityAt(slot, hc.transform.position + dir * Mathf.Lerp(2f, maxAimRange, t));
    }
}

public class AttackButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public void OnPointerDown(PointerEventData e) => LocalHero.Controller?.OnAttackButton(true);
    public void OnPointerUp(PointerEventData e)   => LocalHero.Controller?.OnAttackButton(false);
    void OnDisable() => LocalHero.Controller?.OnAttackButton(false);
}

/// <summary>
/// Registers every spawnable prefab with Netcode at startup (heroes, minions, projectiles, turrets).
/// Host and clients run the same build, so the lists match.
/// </summary>
public class NetworkPrefabRegistrar : MonoBehaviour
{
    public GameObject[] prefabs;

    void Awake()
    {
        var nm = GetComponent<NetworkManager>();
        if (nm == null || prefabs == null) return;
        foreach (var p in prefabs)
        {
            if (p == null) continue;
            try { nm.AddNetworkPrefab(p); }
            catch (System.Exception ex) { Debug.LogWarning($"[Registrar] {p.name}: {ex.Message}"); }
        }
    }
}
