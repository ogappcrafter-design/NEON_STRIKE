// Assets/Scripts/Heroes/Wildcards/LullabyHero.cs
// Neon Strike — LULLABY ("The Street Performer At The End Of Everything")
// Lane:    WILDCARDS
// Role:    Trickster / Skirmisher
// Age:     30s
// Background: Black Brazilian
// Faction: THE LOST
// Stage:   2 — Gravitational indifference.
//          Interacts with vertical surfaces the way most people
//          interact with floors.
//
// He performs every night at the same corner.
// People come. They always come.
// This is either the bravest thing in The Strip
// or the most heartbreaking. Possibly both.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — GRAVITY OPTIONAL
//   Walks on walls and ceilings at 75% speed. (WallRunController.cs)
//   Enemies below him take 15% bonus ability damage (height advantage).
//
// [Q] CARTWHEEL — Roll/Evasion Strike, 7s CD, 400 range
//   Cartwheels through target enemy.
//   70 (+65% AD) physical damage.
//   0.5s evasion window — dodges any targeted ability aimed at him during roll.
//   From wall or ceiling: 30% bonus damage dive attack.
//
// [W] THE SHOW — Performance Zone, 25s CD, 700 placement / 450 radius
//   Sets up his corner for 6s.
//   Allies inside: +15% move speed, -10% cooldowns.
//   Enemies on entry: 0.8s mesmerize (disorientation/stun).
//   Lullaby inside his own show: +20% ability damage.
//   Someone needs to remind people what they're fighting to get back to.
//
// [E] AERIAL — Leap/Air Strike, 16s CD, 700 range
//   Leaps from any surface including walls and ceilings.
//   90 (+75% AD) physical damage in 300 radius on landing.
//   Knocks back enemies 250 units.
//   Landing from ceiling: knockback distance x1.5.
//
// [R] NIGHTLY — Channel Performance, 120s CD, 1000 AOE
//   Every night. Regardless of what's happening.
//   5s channel. All allies GLOBALLY gain +10% damage, +10% damage reduction.
//   All enemies within 1000 range: charmed toward him for 2s.
//   They want to watch. They always come.
//   After 5s: gathered enemies take 300 (+85% AP) magic damage as the finale.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
[RequireComponent(typeof(WallRunController))]
public class LullabyHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Lullaby — Base Stats")]
    public float lullabyAD = 65f;
    public float lullabyAP = 45f;
    // ──  Q — Cartwheel ─────────────────────────────────────────────────────────
    [Header("Q — Cartwheel")]
    public float cartWheelDamage    = 70f;
    public float cartWheelADScaling = 0.65f;
    public float cartWheelRange     = 4f;
    public float cartWheelSpeed     = 14f;
    public float cartWheelDuration  = 0.25f;
    public float evasionWindow      = 0.5f;
    public float wallDiveBonus      = 0.30f;
    public float qCooldown          = 7f;
    // ──  W — The Show ──────────────────────────────────────────────────────────
    [Header("W — The Show")]
    public float showRadius         = 4.5f;
    public float showDuration       = 6f;
    public float showAllySpeedBonus = 0.15f;
    public float showAllyCDR        = 0.10f;
    public float showMesmerizeDur   = 0.8f;
    public float showDamageBonus    = 0.20f;
    public float wCooldown          = 25f;
    // ──  E — Aerial ────────────────────────────────────────────────────────────
    [Header("E — Aerial")]
    public float aerialDamage       = 90f;
    public float aerialADScaling    = 0.75f;
    public float aerialRadius       = 3f;
    public float aerialKnockback    = 2.5f;
    public float ceilingKnockbackMult = 1.5f;
    public float aerialSpeed        = 18f;
    public float eCooldown          = 16f;
    // ──  R — Nightly ───────────────────────────────────────────────────────────
    [Header("R — Nightly")]
    public float nightlyDamage      = 300f;
    public float nightlyAPScaling   = 0.85f;
    public float nightlyRange       = 10f;
    public float nightlyCharmDur    = 2f;
    public float nightlyChannelDur  = 5f;
    public float nightlyAllyBonus   = 0.10f;
    public float nightlyAllyDR      = 0.10f;
    public float rCooldown          = 120f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  State ─────────────────────────────────────────────────────────────────
    private bool  isEvading;
    private bool  isInShowZone;
    private bool  isChannelingNightly;
    private Vector3 activeShowCenter;
    private bool  showActive;
    // ──  Components ────────────────────────────────────────────────────────────
    private WallRunController wallRun;
    // ──  Mesmerized tracking (so enemies only get it once per Show entry) ──────
    private HashSet<ulong> mesmerizedThisShow = new HashSet<ulong>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        wallRun          = GetComponent<WallRunController>();
        abilityPower     = lullabyAP;
        baseAttackDamage = lullabyAD;
        if (IsServer)
        {
            maxHP.Value     = 1020f;
            currentHP.Value = 1020f;
            maxMP.Value     = 455f;
            currentMP.Value = 455f;
        }
        moveSpeed   = 6.2f;
        attackRange = 2.5f;
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        // Wall run controller needs to update every frame server-side
        wallRun?.UpdateSurfaceDetection();
        // Check if Lullaby is inside his own active show zone
        if (showActive)
        {
            float distToShow = Vector3.Distance(transform.position, activeShowCenter);
            isInShowZone     = distToShow <= showRadius;
        }
        else
        {
            isInShowZone = false;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITY DISPATCH
    // ─────────────────────────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPosition)
    {
        switch (slot)
        {
            case 0: CastQServerRpc(targetPosition); break;
            case 1: CastWServerRpc(targetPosition); break;
            case 2: CastEServerRpc(targetPosition); break;
            case 3: CastRServerRpc();               break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — CARTWHEEL
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 38f) return;
        qTimer           = qCooldown;
        currentMP.Value -= 38f;
        StartCoroutine(CartWheelRoutine(targetPos));
    }
    private IEnumerator CartWheelRoutine(Vector3 targetPos)
    {
        Vector3 dir     = (targetPos - transform.position).normalized;
        Vector3 start   = transform.position;
        float   elapsed = 0f;
        // Evasion window — flag that we're evading
        isEvading = true;
        CartWheelVFXClientRpc(start, dir);
        while (elapsed < cartWheelDuration)
        {
            GetComponent<CharacterController>()?.Move(
                dir * cartWheelSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        isEvading = false;
        // Hit detection at landing point
        bool   fromElevated = wallRun != null && wallRun.IsOnAnySurface();
        float  mult         = GetDamageMultiplier() * (fromElevated ? 1f + wallDiveBonus : 1f);
        Collider[] hits = Physics.OverlapSphere(transform.position, 2f);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            // Height advantage check
            float heightMult = wallRun != null
                ? wallRun.GetHeightAdvantageMultiplier(enemy.transform)
                : 1f;
            float dmg = (cartWheelDamage + baseAttackDamage * cartWheelADScaling)
                        * mult * heightMult;
            // Show zone bonus
            if (isInShowZone) dmg *= (1f + showDamageBonus);
            enemy.TakeDamageServerRpc(dmg, DamageType.Physical);
            break; // Single target
        }
    }
    // ──  Evasion: HeroController checks this before applying ability damage ──
    public bool IsCurrentlyEvading() => isEvading;
    [ClientRpc]
    private void CartWheelVFXClientRpc(Vector3 origin, Vector3 direction)
    {
        // Acrobatic cartwheel animation + motion blur trail
        // Color: coat colors streaking in arc
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — THE SHOW
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 65f) return;
        wTimer           = wCooldown;
        currentMP.Value -= 65f;
        mesmerizedThisShow.Clear();
        activeShowCenter = targetPos;
        showActive       = true;
        StartCoroutine(TheShowRoutine(targetPos));
        ShowSpawnClientRpc(targetPos);
    }
    private IEnumerator TheShowRoutine(Vector3 center)
    {
        float elapsed = 0f;
        while (elapsed < showDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, showRadius);
            foreach (var col in hits)
            {
                BaseHero hero = col.GetComponent<BaseHero>();
                if (hero == null) continue;
                if (IsAlly(hero) || hero == this)
                {
                    // Ally buffs — refreshed each tick
                    hero.buffManager?.AddBuff("TheShow_Speed", BuffType.MoveSpeedBonus,
                                              showAllySpeedBonus, 0.3f);
                    hero.buffManager?.AddBuff("TheShow_CDR",   BuffType.CooldownReduction,
                                              showAllyCDR,       0.3f);
                }
                else if (IsEnemy(hero))
                {
                    // Mesmerize on entry — once per enemy per Show
                    ulong id = hero.OwnerClientId;
                    if (!mesmerizedThisShow.Contains(id))
                    {
                        mesmerizedThisShow.Add(id);
                        hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                            StatusEffectType.Stun, showMesmerizeDur, 0f, OwnerClientId);
                    }
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        showActive   = false;
        isInShowZone = false;
        mesmerizedThisShow.Clear();
        ShowExpireClientRpc(center);
    }
    [ClientRpc] private void ShowSpawnClientRpc(Vector3 pos)  { /* Performance corner VFX — warm light circle */ }
    [ClientRpc] private void ShowExpireClientRpc(Vector3 pos) { /* Zone fade */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — AERIAL
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 50f) return;
        eTimer           = eCooldown;
        currentMP.Value -= 50f;
        bool fromCeiling = wallRun != null && wallRun.isOnCeiling.Value;
        StartCoroutine(AerialRoutine(targetPos, fromCeiling));
    }
    private IEnumerator AerialRoutine(Vector3 targetPos, bool fromCeiling)
    {
        Vector3 dir     = (targetPos - transform.position).normalized;
        float   elapsed = 0f;
        float   duration= Vector3.Distance(transform.position, targetPos) / aerialSpeed;
        duration        = Mathf.Clamp(duration, 0.15f, 0.5f);
        AerialVFXClientRpc(transform.position, targetPos);
        while (elapsed < duration)
        {
            GetComponent<CharacterController>()?.Move(
                dir * aerialSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Landing impact
        float kbMult = fromCeiling ? ceilingKnockbackMult : 1f;
        float mult   = GetDamageMultiplier();
        Collider[] hits = Physics.OverlapSphere(transform.position, aerialRadius);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            float heightMult = wallRun != null
                ? wallRun.GetHeightAdvantageMultiplier(enemy.transform)
                : 1f;
            float dmg = (aerialDamage + baseAttackDamage * aerialADScaling)
                        * mult * heightMult;
            if (isInShowZone) dmg *= (1f + showDamageBonus);
            enemy.TakeDamageServerRpc(dmg, DamageType.Physical);
            // Knockback
            Vector3 knockDir = (enemy.transform.position - transform.position).normalized;
            enemy.GetComponent<CharacterController>()?.Move(
                knockDir * aerialKnockback * kbMult);
        }
        LandingImpactClientRpc(transform.position, fromCeiling);
    }
    [ClientRpc] private void AerialVFXClientRpc(Vector3 from, Vector3 to) { /* Arc leap trail */ }
    [ClientRpc] private void LandingImpactClientRpc(Vector3 pos, bool fromCeiling)
    {
        // Shockwave ring on landing
        // fromCeiling: larger ring, more dramatic
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — NIGHTLY
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 110f || isChannelingNightly) return;
        rTimer           = rCooldown;
        currentMP.Value -= 110f;
        StartCoroutine(NightlyRoutine());
    }
    private IEnumerator NightlyRoutine()
    {
        isChannelingNightly = true;
        // Global ally buffs — every ally on the map
        ApplyNightlyAllyBuffs(true);
        // Charm nearby enemies toward Lullaby — they want to watch
        var nearbyEnemies = FindEnemiesInRange(nightlyRange);
        foreach (var enemy in nearbyEnemies)
        {
            enemy.GetComponent<StatusEffectSystem>()?.ApplyCharmWithSource(
                nightlyCharmDur, transform);
        }
        NightlyStartClientRpc();
        // The performance — 5 seconds
        yield return new WaitForSeconds(nightlyChannelDur);
        // Finale — enemies who came to watch pay for it
        float damage = (nightlyDamage + abilityPower * nightlyAPScaling) * GetDamageMultiplier();
        Collider[] finaleHits = Physics.OverlapSphere(transform.position, nightlyRange);
        foreach (var col in finaleHits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
                enemy.TakeDamageServerRpc(damage, DamageType.Magic);
        }
        // Remove global buffs
        ApplyNightlyAllyBuffs(false);
        isChannelingNightly = false;
        NightlyFinaleClientRpc();
    }
    private void ApplyNightlyAllyBuffs(bool apply)
    {
        // Find all allies on the map — global range
        var allHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero == null || !IsAlly(hero) && hero != this) continue;
            if (apply)
            {
                hero.buffManager?.AddBuff("Nightly_DmgBonus",  BuffType.DamageBonus,
                                           nightlyAllyBonus, nightlyChannelDur + 0.5f);
                hero.buffManager?.AddBuff("Nightly_DmgReduce", BuffType.ArmorBonus,
                                           nightlyAllyDR,    nightlyChannelDur + 0.5f);
            }
            else
            {
                hero.buffManager?.RemoveBuff("Nightly_DmgBonus");
                hero.buffManager?.RemoveBuff("Nightly_DmgReduce");
            }
        }
    }
    [ClientRpc]
    private void NightlyStartClientRpc()
    {
        // The performance begins.
        // Lullaby freezes in his corner stance.
        // Neon softens. The golden circle appears beneath him.
        // His coat catches every color of light on The Strip.
        // The music shifts. The whole map can feel it.
        // People come. They always come.
    }
    [ClientRpc]
    private void NightlyFinaleClientRpc()
    {
        // The finale.
        // Everything he's been building for five seconds releases at once.
        // Massive visual burst — his jester hat lights up completely.
        // The golden circle erupts outward.
        // Then it's quiet. He takes a bow.
        // He performs every night. This is why.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private List<BaseHero> FindEnemiesInRange(float range)
    {
        var result   = new List<BaseHero>();
        var colliders = Physics.OverlapSphere(transform.position, range);
        foreach (var col in colliders)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && IsEnemy(h)) result.Add(h);
        }
        return result;
    }
    private void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        baseAttackDamage = lullabyAD + level.Value * 3.5f;
    }
    // HUD accessors
    public float GetQCooldownRatio()       => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()       => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()       => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()       => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  IsChannelingNightly()     => isChannelingNightly;
    public bool  IsInShowZone()            => isInShowZone;
    public bool  IsOnWall()                => wallRun != null && wallRun.IsOnAnySurface();
}
