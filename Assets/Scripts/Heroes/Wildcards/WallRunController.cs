// Assets/Scripts/Heroes/Wildcards/WallRunController.cs
// Neon Strike — WALL RUN CONTROLLER
// Lullaby-only component. Per tech architecture spec.
//
// Implements GRAVITY OPTIONAL passive:
//   Lullaby can walk on vertical surfaces and ceilings at 75% normal speed.
//   Gravity direction shifts based on what surface he's attached to.
//   Enemies below him take 15% bonus damage from his abilities (height advantage).
//
// How it works:
//   Every frame we cast 6 rays (down, up, left, right, forward, back) looking
//   for walkable geometry within snap distance. If a surface is found that isn't
//   the floor, we reorient Lullaby's gravity to that surface normal.
//   CharacterController.Move() always moves relative to current gravity.
//   When no surface is detected we return to normal gravity smoothly.
//
// Integration:
//   LullabyHero.cs calls GetGravityDirection() each Update.
//   LullabyHero.cs calls IsOnElevatedSurface() for height advantage check.
//   HeroController is bypassed for gravity — this component owns it.
using UnityEngine;
using Unity.Netcode;
[RequireComponent(typeof(CharacterController))]
public class WallRunController : NetworkBehaviour
{
    // ──  Settings ──────────────────────────────────────────────────────────────
    [Header("Wall Detection")]
    public float wallSnapDistance   = 0.8f;    // how close to a wall to attach
    public float wallDetachDistance = 1.2f;    // how far before detaching
    public LayerMask wallLayers;               // assign in Inspector — geometry layers
    [Header("Movement")]
    public float wallRunSpeedMult   = 0.75f;   // 75% normal speed on walls
    public float gravityStrength    = 9.8f;    // applied when in normal state
    public float orientationSpeed   = 8f;      // how fast Lullaby reorients to surface
    [Header("Height Advantage")]
    public float heightAdvantageBonus = 0.15f; // 15% bonus damage when above enemy
    public float heightThreshold      = 2.5f;  // must be this many units above to count
    // ──  Networked state ───────────────────────────────────────────────────────
    public NetworkVariable<bool> isOnWall = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> isOnCeiling = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  Private ───────────────────────────────────────────────────────────────
    private CharacterController cc;
    private Vector3 currentGravityDir   = Vector3.down;
    private Vector3 currentSurfaceNormal= Vector3.up;
    private Vector3 wallVelocity        = Vector3.zero;
    private bool    wasOnWallLastFrame;
    // Directions to cast from — all 6 faces
    private static readonly Vector3[] checkDirections = {
        Vector3.down, Vector3.up,
        Vector3.left, Vector3.right,
        Vector3.forward, Vector3.back
    };
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    void Awake() => cc = GetComponent<CharacterController>();
    // ─────────────────────────────────────────────────────────────────────────
    //  SURFACE DETECTION — called by LullabyHero every frame
    // ─────────────────────────────────────────────────────────────────────────
    public void UpdateSurfaceDetection()
    {
        if (!IsOwner && !IsServer) return;
        RaycastHit bestHit    = default;
        Vector3    bestNormal = Vector3.up;
        float      bestDist   = float.MaxValue;
        bool       foundSurface = false;
        foreach (Vector3 dir in checkDirections)
        {
            // Skip straight down — that's just normal standing, handled by CC
            if (dir == Vector3.down && !isOnWall.Value && !isOnCeiling.Value) continue;
            if (Physics.Raycast(transform.position, dir, out RaycastHit hit,
                                wallSnapDistance, wallLayers))
            {
                if (hit.distance < bestDist)
                {
                    bestDist    = hit.distance;
                    bestHit     = hit;
                    bestNormal  = hit.normal;
                    foundSurface = true;
                }
            }
        }
        if (foundSurface)
        {
            // Attach to surface
            currentSurfaceNormal = bestNormal;
            currentGravityDir    = -bestNormal;
            bool ceiling = Vector3.Dot(bestNormal, Vector3.down) > 0.7f;
            bool wall    = !ceiling && Mathf.Abs(Vector3.Dot(bestNormal, Vector3.up)) < 0.3f;
            if (IsServer)
            {
                isOnCeiling.Value = ceiling;
                isOnWall.Value    = wall || ceiling;
            }
            // Orient Lullaby to the surface — feet toward surface normal inverse
            Quaternion targetRot = Quaternion.FromToRotation(transform.up, bestNormal)
                                   * transform.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot,
                                                   orientationSpeed * Time.deltaTime);
            wasOnWallLastFrame = true;
        }
        else
        {
            // Detach — return to normal gravity
            if (wasOnWallLastFrame)
            {
                // Smooth return to upright
                Quaternion targetRot = Quaternion.FromToRotation(transform.up, Vector3.up)
                                       * transform.rotation;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot,
                                                       orientationSpeed * Time.deltaTime);
            }
            currentGravityDir    = Vector3.down;
            currentSurfaceNormal = Vector3.up;
            if (IsServer)
            {
                isOnWall.Value    = false;
                isOnCeiling.Value = false;
            }
            wasOnWallLastFrame = false;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API — LullabyHero calls these
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Returns gravity vector relative to current surface.
    /// LullabyHero.Update() applies this instead of Vector3.down.
    /// </summary>
    public Vector3 GetGravityDirection() => currentGravityDir;
    /// <summary>
    /// Returns current surface normal for projecting movement onto surface.
    /// </summary>
    public Vector3 GetSurfaceNormal() => currentSurfaceNormal;
    /// <summary>
    /// Movement speed multiplier — 0.75 on walls/ceilings, 1.0 on floor.
    /// </summary>
    public float GetSpeedMultiplier()
        => (isOnWall.Value || isOnCeiling.Value) ? wallRunSpeedMult : 1f;
    /// <summary>
    /// Returns true if Lullaby is meaningfully above a target.
    /// LullabyHero uses this to determine height advantage damage bonus.
    /// </summary>
    public bool IsAboveTarget(Transform target)
    {
        if (target == null) return false;
        return (transform.position.y - target.position.y) >= heightThreshold;
    }
    /// <summary>
    /// Returns damage multiplier: 1.15 if above target, 1.0 otherwise.
    /// Called in every LullabyHero ability before applying damage.
    /// </summary>
    public float GetHeightAdvantageMultiplier(Transform target)
        => IsAboveTarget(target) ? 1f + heightAdvantageBonus : 1f;
    /// <summary>
    /// Projects an input direction onto the current wall/ceiling surface
    /// so movement feels correct on vertical surfaces.
    /// </summary>
    public Vector3 ProjectMovementToSurface(Vector3 inputDirection)
    {
        if (!isOnWall.Value && !isOnCeiling.Value) return inputDirection;
        return Vector3.ProjectOnPlane(inputDirection, currentSurfaceNormal).normalized;
    }
    /// <summary>True if currently on any non-floor surface.</summary>
    public bool IsOnAnySurface() => isOnWall.Value || isOnCeiling.Value;
}
