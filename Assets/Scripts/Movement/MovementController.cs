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
    }

    public bool HasDestination => hasDestination;

    // ── Server simulation ────────────────────────────────────────────────────
    void FixedUpdate()
    {
        if (!IsServer || cc == null || hero == null) return;

        Vector3 horizontal = Vector3.zero;

        if (hasDestination && (fx == null || fx.CanMove()))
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
