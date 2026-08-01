// Assets/Scripts/Camera/MobaCamera.cs
// Neon Strike — MOBA CAMERA
// Top-down follow camera for the local hero with scroll zoom, optional edge/WASD
// pan, and Space to recenter. Pure client-side presentation.
using UnityEngine;

public class MobaCamera : MonoBehaviour
{
    [Header("Follow")]
    public Vector3 offset = new Vector3(0f, 20f, -12f);
    public float followLerp = 12f;
    public bool lockedToHero = true;

    [Header("Pan (when unlocked)")]
    public float panSpeed = 28f;
    public float edgePixels = 10f;
    public KeyCode recenterKey = KeyCode.Space;

    [Header("Zoom")]
    public float zoomSpeed = 8f;
    public float minHeight = 13f;
    public float maxHeight = 30f;

    private Transform target;
    private Vector3 panOffset;
    private bool externalPan;      // set by MobileCameraInput; suppresses mouse/keys

    /// <summary>
    /// Drive the pan offset from another source (mobile touch peek / minimap tap)
    /// instead of the desktop edge-scroll + WASD path.
    /// </summary>
    public void SetPanOffset(Vector3 offsetFromHero)
    {
        panOffset = offsetFromHero;
        externalPan = true;
    }

    void LateUpdate()
    {
        if (target == null)
        {
            var h = HUDUtil.LocalHero();
            if (h == null) return;
            target = h.transform;
        }

        // Desktop-only pointer input; on touch devices MobileCameraInput drives
        // zoom (pinch) and pan (drag), so reading the mouse here would fight it.
        bool pointerInput = !externalPan && !Application.isMobilePlatform;

        if (pointerInput)
        {
            // Zoom adjusts offset height/depth proportionally.
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float h = Mathf.Clamp(offset.y - scroll * zoomSpeed, minHeight, maxHeight);
                float ratio = h / Mathf.Max(0.01f, offset.y);
                offset = new Vector3(offset.x, h, offset.z * ratio);
            }

            if (!lockedToHero)
            {
                Vector3 p = Vector3.zero;
                if (Input.GetKey(KeyCode.W) || Input.mousePosition.y >= Screen.height - edgePixels) p.z += 1;
                if (Input.GetKey(KeyCode.S) || Input.mousePosition.y <= edgePixels) p.z -= 1;
                if (Input.GetKey(KeyCode.D) || Input.mousePosition.x >= Screen.width - edgePixels) p.x += 1;
                if (Input.GetKey(KeyCode.A) || Input.mousePosition.x <= edgePixels) p.x -= 1;
                panOffset += p.normalized * panSpeed * Time.deltaTime;
                if (Input.GetKeyDown(recenterKey)) panOffset = Vector3.zero;
            }
            else panOffset = Vector3.zero;
        }

        Vector3 desired = target.position + panOffset + offset;
        transform.position = Vector3.Lerp(transform.position, desired, followLerp * Time.deltaTime);
        transform.LookAt(target.position + panOffset);
    }
}
