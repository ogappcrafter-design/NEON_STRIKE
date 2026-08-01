// Assets/Scripts/Movement/HeroInput.cs
// Neon Strike — HERO INPUT (owner-only)
// Translates mouse/keyboard into movement + attack intent for the local player.
// Right-click an enemy → attack it; right-click ground → move; S → stop;
// A then click → attack-move. Q/W/E/R are handled by AbilityBar.
using UnityEngine;
using Unity.Netcode;

public class HeroInput : NetworkBehaviour
{
    [Header("Raycast")]
    public Camera cam;
    public LayerMask groundMask = ~0;
    public LayerMask targetableMask = ~0;
    public float rayDistance = 400f;

    private MovementController move;
    private AutoAttackController attack;
    private BaseHero hero;
    private bool attackMoveArmed;

    void Awake()
    {
        move = GetComponent<MovementController>();
        attack = GetComponent<AutoAttackController>();
        hero = GetComponent<BaseHero>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner && cam == null) cam = Camera.main;

        // On Android/iOS Unity reports touches as mouse clicks, so this desktop
        // path would fire on every HUD tap and fight TouchHeroInput. Mobile input
        // is owned by TouchHeroInput; stand down when it's present or on device.
        if (Application.isMobilePlatform || GetComponent<TouchHeroInput>() != null)
            enabled = false;
    }

    void Update()
    {
        if (!IsOwner || cam == null) return;
        // Never consume a tap that landed on the HUD (ability buttons, joystick).
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

        if (Input.GetKeyDown(KeyCode.A)) attackMoveArmed = true;
        if (Input.GetKeyDown(KeyCode.S)) { move.StopServerRpc(); attack.StopAttackServerRpc(); }

        bool primary = Input.GetMouseButtonDown(0) && attackMoveArmed;  // attack-move click
        bool order   = Input.GetMouseButtonDown(1);                     // right-click order

        if (primary || order)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);

            // Enemy under cursor → attack it.
            if (Physics.Raycast(ray, out var hit, rayDistance, targetableMask))
            {
                var dmg = hit.collider.GetComponentInParent<IDamageable>();
                if (dmg != null && dmg.Team != hero.Team && dmg.Team != NeonTeam.None)
                {
                    var no = hit.collider.GetComponentInParent<NetworkObject>();
                    if (no != null) { attack.AttackTargetServerRpc(no); attackMoveArmed = false; return; }
                }
            }
            // Otherwise move to the ground point.
            if (Physics.Raycast(ray, out var g, rayDistance, groundMask))
            {
                attack.StopAttackServerRpc();
                move.MoveToServerRpc(g.point);
            }
            attackMoveArmed = false;
        }
    }
}
