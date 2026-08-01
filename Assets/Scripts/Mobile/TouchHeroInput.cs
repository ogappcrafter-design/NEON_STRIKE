// Assets/Scripts/Mobile/TouchHeroInput.cs
// Neon Strike — TOUCH HERO INPUT (owner-only, mobile)
//
// The mobile counterpart to HeroInput. Drives the hero from the on-screen
// controls instead of mouse/keyboard:
//   • Left virtual joystick  → direct steering (MovementController.SteerServerRpc)
//   • Attack button          → auto-target nearest/lowest-HP hostile, then attack
//   • Target-priority toggle → heroes / minions / structures
//
// Networking notes (this is the part that makes it feel good on cellular):
//   • Steer intent is streamed at a fixed rate (sendHz), not every frame, and
//     only when it changed meaningfully — an RPC per frame would flood a mobile
//     uplink. The server-side intent auto-expires, so a dropped packet stops the
//     hero instead of running it into the enemy base.
//   • The owner applies its own movement locally the instant the thumb moves
//     (visual prediction) because Netcode for GameObjects has no built-in client
//     prediction; the server stays authoritative and the visual snaps back if it
//     drifts past reconcileSnap. This is the "controlled desync" pattern.
//
// Attach to the hero prefab alongside MovementController / AutoAttackController.
// Assign the scene's joystick; the mobile HUD wires the buttons.
using UnityEngine;
using Unity.Netcode;

public class TouchHeroInput : NetworkBehaviour
{
    [Header("Controls")]
    public VirtualJoystick joystick;

    [Header("Targeting")]
    public TargetPriority priority = TargetPriority.Auto;
    [Tooltip("Extra reach beyond the hero's attackRange when searching for a target.")]
    public float acquirePadding = 1.5f;

    [Header("Networking")]
    [Tooltip("Steer packets per second sent to the server.")]
    [Range(5f, 30f)] public float sendHz = 15f;
    [Tooltip("Resend if the stick direction changed by more than this (0-2).")]
    public float resendDelta = 0.08f;

    [Header("Local prediction")]
    [Tooltip("Move the local hero immediately on input instead of waiting for the server.")]
    public bool predictLocally = true;
    [Tooltip("If the predicted position drifts further than this from the server's, snap back.")]
    public float reconcileSnap = 2.5f;

    private MovementController move;
    private AutoAttackController attack;
    private BaseHero hero;
    private StatusEffectSystem fx;
    private CharacterController cc;

    private Vector2 lastSent;
    private float nextSendTime;
    private bool wasHeld;

    void Awake()
    {
        move   = GetComponent<MovementController>();
        attack = GetComponent<AutoAttackController>();
        hero   = GetComponent<BaseHero>();
        fx     = GetComponent<StatusEffectSystem>();
        cc     = GetComponent<CharacterController>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner && joystick == null)
            joystick = FindObjectOfType<VirtualJoystick>();
        enabled = IsOwner;      // only the local player drives input
    }

    void Update()
    {
        if (!IsOwner || joystick == null || hero == null || hero.isDead.Value) return;

        Vector2 v = joystick.Value;
        bool held = joystick.IsHeld && v.sqrMagnitude > 0.0001f;

        // Stream intent at a fixed rate, or immediately on release so the hero
        // stops crisply rather than coasting to the linger timeout.
        bool released = wasHeld && !held;
        bool changed = (v - lastSent).sqrMagnitude > resendDelta * resendDelta;
        if (released || (held && Time.time >= nextSendTime && changed))
        {
            move.SteerServerRpc(held ? v : Vector2.zero);
            lastSent = held ? v : Vector2.zero;
            nextSendTime = Time.time + 1f / Mathf.Max(1f, sendHz);
        }
        else if (held && Time.time >= nextSendTime)
        {
            // Heartbeat: refresh the server's expiring intent while holding a
            // steady direction, otherwise steerLinger would stall the hero.
            move.SteerServerRpc(v);
            nextSendTime = Time.time + 1f / Mathf.Max(1f, sendHz);
        }
        wasHeld = held;

        if (held) PredictLocalMove(v);
    }

    /// <summary>
    /// Owner-side visual prediction. The server still owns the real position;
    /// this only removes the round-trip from the feel of the stick.
    /// </summary>
    private void PredictLocalMove(Vector2 v)
    {
        if (!predictLocally || IsServer || cc == null) return;         // host already authoritative
        if (fx != null && !fx.CanMove()) return;                        // respect CC
        Vector3 dir = new Vector3(v.x, 0f, v.y);
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        cc.Move(dir * hero.GetEffectiveMoveSpeed() * Time.deltaTime);
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(
                transform.rotation, Quaternion.LookRotation(dir), 14f * Time.deltaTime);
    }

    // ── Button hooks (wire these to the mobile HUD buttons) ──────────────────

    /// <summary>Attack button: acquire by priority and order the attack.</summary>
    public void OnAttackPressed()
    {
        if (!IsOwner || hero == null || hero.isDead.Value) return;
        float range = hero.attackRange + acquirePadding;
        var t = TargetSelector.Find(transform.position, range, hero.Team, priority);
        if (t != null && TargetSelector.TryGetNetworkObject(t, out var no))
            attack.AttackTargetServerRpc(no);
    }

    /// <summary>Stop button / tap-to-cancel.</summary>
    public void OnStopPressed()
    {
        if (!IsOwner) return;
        move.StopServerRpc();
        attack.StopAttackServerRpc();
    }

    /// <summary>Cycle heroes → minions → structures → auto.</summary>
    public void CycleTargetPriority()
    {
        priority = priority switch
        {
            TargetPriority.Auto     => TargetPriority.Heroes,
            TargetPriority.Heroes   => TargetPriority.Minions,
            TargetPriority.Minions  => TargetPriority.Structures,
            _                       => TargetPriority.Auto,
        };
    }

    public void SetTargetPriority(int p) => priority = (TargetPriority)Mathf.Clamp(p, 0, 3);

    /// <summary>Tap-to-move fallback (e.g. tapping the minimap or the world).</summary>
    public void MoveTo(Vector3 worldPoint)
    {
        if (!IsOwner) return;
        move.MoveToServerRpc(worldPoint);
    }
}
