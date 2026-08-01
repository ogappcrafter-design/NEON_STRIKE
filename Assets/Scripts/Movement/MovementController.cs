// Assets/Scripts/Movement/MovementController.cs
// Neon Strike — MOVEMENT CONTROLLER
// Server-authoritative MOBA locomotion. The owning client sends a destination
// (MoveToServerRpc); the server pathfinds on the baked NavMesh and steers the
// hero with its CharacterController, honoring crowd-control (CanMove) and slows
// (GetEffectiveMoveSpeed). Clients see the result via NetworkTransform.
//
// Pair with a server-authoritative NetworkTransform (NOT ClientNetworkTransform)
// since the server owns position.
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

[RequireComponent(typeof(CharacterController))]
public class MovementController : NetworkBehaviour
{
    [Header("Steering")]
    public float stoppingDistance = 0.4f;
    public float rotationSpeed = 14f;
    public float gravity = 20f;
    public float repathThreshold = 1.5f;   // re-path if the moving target drifts this far

    [Header("Mobile joystick steering")]
    [Tooltip("How long a steer intent stays valid without a fresh packet. Covers " +
             "normal send-interval jitter; expires quickly if the client goes silent.")]
    public float steerLinger = 0.35f;

    private Vector3 steerDir;
    private float steerExpiry;
    /// <summary>True while a fresh joystick intent is driving movement.</summary>
    public bool IsSteering => steerDir.sqrMagnitude > 0.0001f && Time.time <= steerExpiry;

    private CharacterController cc;
    private BaseHero hero;
    private StatusEffectSystem fx;

    private readonly NavMeshPath path = new NavMeshPath();
    private Vector3[] corners = System.Array.Empty<Vector3>();
    private int cornerIndex;
    private bool hasDestination;
    private Vector3 lastRequested;
    private float verticalVel;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        hero = GetComponent<BaseHero>();
        fx = GetComponent<StatusEffectSystem>();
    }

    // ── Owner → server intent ────────────────────────────────────────────────
    [ServerRpc] public void MoveToServerRpc(Vector3 destination) => SetDestination(destination);
    [ServerRpc] public void StopServerRpc() => Stop();

    /// <summary>
    /// Mobile joystick steering. The owner streams a world-space direction at a
    /// fixed rate; the server steers directly (no pathfinding) the way mobile
    /// MOBAs do. The intent auto-expires so a dropped packet can't leave a hero
    /// walking forever — critical on flaky cellular connections.
    /// </summary>
    [ServerRpc]
    public void SteerServerRpc(Vector2 dir)
    {
        if (!IsServer) return;
        Vector3 d = new Vector3(dir.x, 0f, dir.y);
        if (d.sqrMagnitude > 1f) d.Normalize();
        steerDir = d;
        steerExpiry = Time.time + steerLinger;
        if (d.sqrMagnitude > 0.0001f)
        {
            // Direct steering overrides any click-to-move path.
            hasDestination = false;
            corners = System.Array.Empty<Vector3>();
        }
    }

    // ── Server API (also called by AutoAttackController to chase) ────────────
    public void SetDestination(Vector3 destination)
    {
        if (!IsServer) return;
        lastRequested = destination;
        if (NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, path)
            && path.corners.Length > 1)
            corners = path.corners;
        else
            corners = new[] { transform.position, destination }; // straight-line fallback (no NavMesh)
        cornerIndex = 1;
        hasDestination = true;
    }

    public void Stop()
    {
        if (!IsServer) return;
        hasDestination = false;
        corners = System.Array.Empty<Vector3>();
        steerDir = Vector3.zero;   // also cancel joystick intent
    }

    public bool HasDestination => hasDestination;

    // ── Server simulation ────────────────────────────────────────────────────
    void FixedUpdate()
    {
        if (!IsServer || cc == null || hero == null) return;

        Vector3 horizontal = Vector3.zero;
        bool canMove = fx == null || fx.CanMove();

        // Joystick steering takes priority over click-to-move pathing.
        if (IsSteering && canMove)
        {
            Vector3 dir = steerDir.normalized;
            horizontal = dir * hero.GetEffectiveMoveSpeed();
            transform.rotation = Quaternion.Slerp(
                transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * Time.fixedDeltaTime);
        }
        else if (hasDestination && canMove)
        {
            Vector3 target = corners[Mathf.Min(cornerIndex, corners.Length - 1)];
            Vector3 flat = target - transform.position; flat.y = 0f;

            if (flat.magnitude <= stoppingDistance)
            {
                if (cornerIndex < corners.Length - 1) cornerIndex++;
                else hasDestination = false;
            }
            else
            {
                Vector3 dir = flat.normalized;
                horizontal = dir * hero.GetEffectiveMoveSpeed();
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * Time.fixedDeltaTime);
            }
        }

        // Gravity keeps the controller grounded on slopes/steps.
        if (cc.isGrounded && verticalVel < 0f) verticalVel = -1f;
        else verticalVel -= gravity * Time.fixedDeltaTime;

        Vector3 move = horizontal;
        move.y = verticalVel;
        cc.Move(move * Time.fixedDeltaTime);
    }

    /// <summary>Re-path toward a moving target without spamming CalculatePath.</summary>
    public void ChaseToward(Vector3 targetPos)
    {
        if (!IsServer) return;
        if (!hasDestination || (lastRequested - targetPos).sqrMagnitude > repathThreshold * repathThreshold)
            SetDestination(targetPos);
    }
}
