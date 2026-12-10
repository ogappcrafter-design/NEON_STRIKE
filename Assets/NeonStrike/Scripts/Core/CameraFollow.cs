// Assets/Scripts/Core/CameraFollow.cs
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 15f, -10f);
    public float smoothSpeed = 5f;

    // Minimap peek: while a finger is on the minimap the camera looks there instead
    Vector3? peek;
    Vector3 lookPoint;
    bool hasLook;

    public void SetPeek(Vector3? worldPoint) => peek = worldPoint;
    public bool IsPeeking => peek.HasValue;

    void LateUpdate()
    {
        if (target == null && !peek.HasValue) return;

        Vector3 focus = peek ?? target.position;
        float speed = peek.HasValue ? 14f : smoothSpeed;
        lookPoint = hasLook ? Vector3.Lerp(lookPoint, focus, (peek.HasValue ? 14f : 20f) * Time.deltaTime) : focus;
        hasLook = true;
        transform.position = Vector3.Lerp(transform.position, focus + offset, speed * Time.deltaTime);
        transform.LookAt(lookPoint);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}
