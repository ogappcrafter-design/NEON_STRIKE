// Assets/NeonStrike/Scripts/Hero/HeroController.cs
// Neon Strike — Hero Controller (CANONICAL — replaces HeroController.cs / _Updated / _Fixed)
//
// Owner side: reads the virtual joystick and ability buttons, sends input to the server.
// Server side: drives BaseHero.ServerTick (movement, regen) every frame.
//
// Mobile cast model (what players expect from mobile MOBAs):
//   • TAP an ability button      → quick-cast, auto-aims at the nearest enemy hero in range,
//                                   otherwise straight ahead.
//   • DRAG an ability button     → AbilityAimButton calls CastAbilityAt() with the aimed point.

using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(BaseHero))]
public class HeroController : NetworkBehaviour
{
    [Header("Input")]
    public VirtualJoystick movementJoystick;

    [Header("Quick-cast auto aim")]
    [Tooltip("How far quick-cast looks for an enemy to aim at")]
    public float autoAimRange = 9f;
    [Tooltip("Default cast distance when no enemy is in range")]
    public float defaultCastDistance = 5f;

    [Header("Network")]
    [Tooltip("Movement input messages per second sent to the server")]
    public float inputSendRate = 20f;

    private BaseHero      hero;
    private RespawnSystem respawnSystem;
    private Vector2       lastSentInput;
    private float         sendTimer;

    void Awake()
    {
        hero          = GetComponent<BaseHero>();
        respawnSystem = GetComponent<RespawnSystem>();
    }

    private float joystickSearchTimer;

    public override void OnNetworkSpawn()
    {
        if (IsOwner && !hero.isBot) ResolveJoystick();
    }

    /// <summary>
    /// The hero spawns the moment the host starts, but the HUD (and its joystick) is only switched
    /// on after the fade-in. FindObjectOfType skips inactive objects by default, so the old
    /// one-time lookup found nothing and the joystick was never connected. We include inactive
    /// objects and keep retrying until it is found.
    /// </summary>
    private void ResolveJoystick()
    {
        if (movementJoystick == null)
            movementJoystick = FindObjectOfType<VirtualJoystick>(true);
    }

    void Update()
    {
        if (hero == null) return;

        if (IsOwner && !hero.isBot) SendMovementInput();
#if UNITY_EDITOR
        if (IsOwner && !hero.isBot && Input.GetKeyDown(KeyCode.B)) OnRecallButton();
#endif
        if (IsServer) hero.ServerTick(Time.deltaTime);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MOVEMENT INPUT
    // ─────────────────────────────────────────────────────────────────────────

    private void SendMovementInput()
    {
        if (movementJoystick == null)
        {
            joystickSearchTimer -= Time.deltaTime;
            if (joystickSearchTimer <= 0f) { joystickSearchTimer = 0.25f; ResolveJoystick(); }
        }
        Vector2 input = movementJoystick != null ? movementJoystick.InputDirection : Vector2.zero;
#if UNITY_EDITOR
        // Keyboard fallback so you can test in the editor without a touch screen
        if (input == Vector2.zero) input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        if (input.magnitude < 0.1f) input = Vector2.zero;
        if (IsDead()) input = Vector2.zero;

        if (IsServer) { hero.SetMoveInputLocal(input); return; }

        sendTimer += Time.deltaTime;
        bool changedALot = (input - lastSentInput).sqrMagnitude > 0.01f;
        bool stopped     = input == Vector2.zero && lastSentInput != Vector2.zero;
        if (stopped || (changedALot && sendTimer >= 1f / inputSendRate) || sendTimer >= 0.5f)
        {
            hero.SubmitMoveInputServerRpc(input);
            lastSentInput = input;
            sendTimer = 0f;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITIES — wire UI buttons to these
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Quick-cast. Hook Q/W/E/R buttons here with slot 0/1/2/3.</summary>
    public void OnAbilityButtonPressed(int slot)
    {
        if (!IsOwner || hero == null || IsDead()) return;
        CastAbilityAt(slot, FindQuickCastTarget());
    }

    /// <summary>RECALL button (League's B): channel home; tap again to cancel.</summary>
    public void OnRecallButton()
    {
        if (!IsOwner || hero == null || IsDead()) return;
        hero.RequestRecall();
    }

    /// <summary>Attack button: wire PointerDown → (true), PointerUp → (false).</summary>
    public void OnAttackButton(bool held)
    {
        if (!IsOwner || hero == null) return;
        if (IsServer) hero.SetAttackHeldLocal(held);
        else hero.SetAttackHeldServerRpc(held);
    }

    /// <summary>Aimed cast at a world position (from drag-to-aim buttons).</summary>
    public void CastAbilityAt(int slot, Vector3 worldTarget)
    {
        if (!IsOwner || hero == null || IsDead()) return;
        if (hero.statusEffects != null && !hero.statusEffects.CanCastAbilities()) return;
        if (hero.AbilityRank(slot) == 0)
        {
            HUDManager.PostToast(hero.CanRankUp(slot) ? "Tap the + to learn it first" : slot == 3 ? "Ultimate unlocks at level 6" : "Not learned yet");
            return;
        }

        if (IsServer) hero.ServerCast(slot, worldTarget);   // host: no round trip
        else          hero.CastAbilityServerRpc(slot, worldTarget);
    }

    private Vector3 FindQuickCastTarget()
    {
        BaseHero best = null;
        float bestDist = autoAimRange;
        foreach (var col in Physics.OverlapSphere(transform.position, autoAimRange))
        {
            BaseHero other = col.GetComponent<BaseHero>();
            if (other == null || !hero.IsEnemy(other)) continue;
            float d = Vector3.Distance(transform.position, other.transform.position);
            if (d < bestDist) { bestDist = d; best = other; }
        }
        return best != null ? best.transform.position
                            : transform.position + transform.forward * defaultCastDistance;
    }

    private bool IsDead() => (respawnSystem != null && respawnSystem.isDead.Value) || hero.IsDead;
}
