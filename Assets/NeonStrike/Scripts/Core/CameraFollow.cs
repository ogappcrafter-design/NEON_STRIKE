// Assets/Scripts/Core/CameraFollow.cs
using UnityEngine;

/// <summary>
/// League of Legends camera: tilted 56° below the horizon, 40° vertical field of view, and it never
/// turns. It only slides, keeping your hero dead centre (like League's locked camera).
/// Holding a finger on the minimap slides it to that spot; letting go glides it back.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    public const float LeaguePitch = 56f;   // degrees below the horizon
    public const float LeagueFov   = 40f;   // vertical field of view, degrees

    public Transform target;
    [Tooltip("Metres from the camera to the spot under your hero. 22 m frames a 1.85 m hero about like League's default zoom.")]
    public float distance = 22f;
    [Tooltip("How tightly the camera sticks to your hero. High = League's rigid locked camera.")]
    public float followSharpness = 25f;
    [Tooltip("How fast the camera slides to a minimap peek and back.")]
    public float peekSharpness = 14f;
    [Tooltip("A jump bigger than this (respawn, recall) snaps the camera instead of sliding it.")]
    public float snapDistance = 15f;

    // Minimap peek: while a finger is on the minimap the camera looks there instead
    Vector3? peek;
    Vector3 focus;
    bool hasFocus;
    float glideBack;          // seconds left of the smooth return after a peek
    Camera cam;

    public static Quaternion Rotation => Quaternion.Euler(LeaguePitch, 0f, 0f);
    public Vector3 Offset => Rotation * new Vector3(0f, 0f, -distance);

    public void SetPeek(Vector3? worldPoint)
    {
        if (peek.HasValue && !worldPoint.HasValue) glideBack = 0.6f;
        peek = worldPoint;
    }

    public bool IsPeeking => peek.HasValue;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.fieldOfView = LeagueFov;
        transform.rotation = Rotation;
    }

    void LateUpdate()
    {
        if (target == null && !peek.HasValue) return;

        Vector3 want = peek ?? target.position;
        float sharp = followSharpness;
        if (peek.HasValue || glideBack > 0f) sharp = peekSharpness;
        glideBack = Mathf.Max(0f, glideBack - Time.deltaTime);

        if (!hasFocus || (!peek.HasValue && glideBack <= 0f && (want - focus).sqrMagnitude > snapDistance * snapDistance))
            focus = want;                                                   // first frame, respawn, recall
        else
            focus = Vector3.Lerp(focus, want, 1f - Mathf.Exp(-sharp * Time.deltaTime));
        hasFocus = true;

        transform.rotation = Rotation;                                      // never turns, never wobbles
        transform.position = focus + Offset;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        hasFocus = false;                                                   // jump straight to the new hero
    }
}
