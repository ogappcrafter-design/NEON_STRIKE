// Assets/Scripts/Heroes/Wildcards/NanaBlessedHero.cs
// Neon Strike — NANA BLESSED ("Seventy Years Of Not Taking Anyone's Nonsense")
// Lane:    WILDCARDS
// Role:    Support / Controller
// Age:     72
// Background: West African, Ghanaian
// Faction: THE LOST
// Stage:   None. Completely immune. Has been since birth.
//          Uses this fact with zero humility.
//
// Has lived in the same two block radius her entire life.
// STRIKE or no STRIKE she is not leaving.
// Anyone who thinks otherwise is welcome to try telling her that.
// She brings IRON PASTORAL food sometimes.
// Neither of them discusses this.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — NOT LEAVING
//   Completely immune to STRIKE corruption debuffs (damage still applies).
//   Enemies within 300 range: corruption ability cooldowns +20%.
//   She has been here longer than STRIKE has existed.
//   IRON PASTORAL CONNECTION: if Iron Pastoral on same team,
//   her passive STRIKE immunity extends to him as well.
//   She brings him food. She watches over him.
//   She does not explain either of these things.
//
// [Q] YOU SIT DOWN NOW — Targeted, 10s CD, 600 range
//   Root 1.5s + Silence 1s. 50 (+45% AP) magic damage.
//   Stage 3+ target: root extends to 2.5s.
//   She has said this exact thing for 70 years.
//   It has not stopped working.
//
// [W] CHURCH HAT — Ally Shield, 18s CD, 700 range
//   Shields ally 150 (+80% AP) HP for 4s.
//   Grants STRIKE corruption debuff immunity for duration.
//   Animation: deliberate. Dignified. She removes it herself.
//   She can survive without the hat. They need it more.
//
// [E] I'VE SEEN WORSE — AOE Fear + Slow, 22s CD, 500 radius
//   Enemies feared 1.5s (flee away from Nana) + 40% slow 2s.
//   70 (+55% AP) magic damage.
//   She is four foot eleven. They all run.
//
// [R] MY TWO BLOCKS — Zone, 140s CD, 800 range / 600 radius
//   Claims her territory for 8s.
//   Allies inside: +40% healing received, STRIKE effects nullified.
//   Enemies inside: 40/60/80 DPS from unimpressed disapproval.
//   End of duration: all enemies inside rooted 2s.
//   She was here before STRIKE. She will be here after.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class NanaBlessedHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Nana — Base Stats")]
    public float nanaAP = 65f;
    // ──  Passive — Not Leaving ────────────────────────────────────────────────
    [Header("Passive — Not Leaving")]
    public float corruptionCDSlowRange  = 3f;    // 300 units
    public float corruptionCDSlow       = 0.20f; // +20% to enemy corruption CDs
    private BaseHero ironPastoralAlly;           // set at match start
    // ──  Q — You Sit Down Now ──────────────────────────────────────────────────
    [Header("Q — You Sit Down Now")]
    public float youSitDamage           = 50f;
    public float youSitAPScaling        = 0.45f;
    public float youSitRootBase         = 1.5f;
    public float youSitRootHighStage    = 2.5f;  // Stage 3+
    public float youSitSilenceDur       = 1f;
    public float qCooldown              = 10f;
    // ──  W — Church Hat ────────────────────────────────────────────────────────
    [Header("W — Church Hat")]
    public float churchHatShield        = 150f;
    public float churchHatAPScaling     = 0.80f;
    public float churchHatDuration      = 4f;
    public float wCooldown              = 18f;
    // Networked — HUD shows who has the hat
    public NetworkVariable<ulong> hatWearerId = new NetworkVariable<ulong>(
        ulong.MaxValue,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ──  E — I've Seen Worse ───────────────────────────────────────────────────
    [Header("E — I've Seen Worse")]
    public float iveSeenWorseDamage     = 70f;
    public float iveSeenWorseAPScaling  = 0.55f;
    public float iveSeenWorseRadius     = 5f;
    public float fearDuration           = 1.5f;
    public float fearMoveSpeed          = 5.5f;  // speed while fleeing
    public float fearSlowAmount         = 0.40f;
    public float fearSlowDuration       = 2f;
    public float eCooldown              = 22f;
    // ──  R — My Two Blocks ─────────────────────────────────────────────────────
    [Header("R — My Two Blocks")]
    public float twoBLocksRadius        = 6f;    // 600 units
    public float twoBlocksDuration      = 8f;
    public float allyHealingBonus       = 0.40f; // +40% healing inside
    public float enemyDPS               = 40f;
    public float endRootDuration        = 2f;
    public float rCooldown              = 140f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Fear tracking ─────────────────────────────────────────────────────────
    private Dictionary<ulong, float> fearTimers = new Dictionary<ulong, float>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower = nanaAP;
        if (IsServer)
        {
            maxHP.Value     = 1100f;
            currentHP.Value = 1100f;
            maxMP.Value     = 500f;
            currentMP.Value = 500f;
            StartCoroutine(ScanForIronPastoral());
        }
        moveSpeed   = 5.0f;
        attackRange = 3f;
        // Passive STRIKE immunity — permanent buff flag
        buffManager?.AddPermanentBuff("NotLeaving_StrikeImmune",
            BuffType.ArmorBonus, 0f); // magnitude 0 — just a presence flag
    }
    private IEnumerator ScanForIronPastoral()
    {
        yield return new WaitForSeconds(1.5f);
        var all = FindObjectsOfType<BaseHero>();
        foreach (var h in all)
        {
            if (h != null && h.GetType().Name == "IronPastoralHero" && IsAlly(h))
            {
                ironPastoralAlly = h;
                // Extend STRIKE immunity to him
                h.buffManager?.AddPermanentBuff("NanaBlessing_StrikeImmune",
                    BuffType.ArmorBonus, 0f);
                IronPastoralFoundClientRpc(
                    h.GetComponent<NetworkObject>().NetworkObjectId);
                break;
            }
        }
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickPassiveAura();
        TickFear();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PASSIVE AURA — corruption CD slow on nearby enemies
    // ─────────────────────────────────────────────────────────────────────────
    private void TickPassiveAura()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, corruptionCDSlowRange);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            // Apply corruption CD slow via buff (refreshed each tick)
            enemy.buffManager?.AddBuff("Nana_CorruptionSlow",
                BuffType.CooldownReduction, -corruptionCDSlow, 0.3f);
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
            case 2: CastEServerRpc();               break;
            case 3: CastRServerRpc(targetPosition); break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — YOU SIT DOWN NOW
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 40f) return;
        qTimer          = qCooldown;
        currentMP.Value -= 40f;
        BaseHero target = FindClosestEnemy(targetPos, 6f);
        if (target == null) return;
        float dmg = (youSitDamage + abilityPower * youSitAPScaling)
                    * GetDamageMultiplier();
        target.TakeDamageServerRpc(dmg, DamageType.Magic);
        // Stage 3+ gets longer root — she has seen everything
        float rootDur = youSitRootBase;
        CorruptionSystem cs = target.GetComponent<CorruptionSystem>();
        if (cs != null && cs.currentStage.Value >= 3)
            rootDur = youSitRootHighStage;
        StatusEffectSystem ses = target.GetComponent<StatusEffectSystem>();
        ses?.ApplyEffectServerRpc(StatusEffectType.Root,    rootDur,          0f, OwnerClientId);
        ses?.ApplyEffectServerRpc(StatusEffectType.Silence, youSitSilenceDur, 0f, OwnerClientId);
        YouSitDownClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId, rootDur);
    }
    [ClientRpc]
    private void YouSitDownClientRpc(ulong targetNetId, float rootDuration)
    {
        // Nana gestures. The enemy sits.
        // She has said this exact thing for 70 years.
        // The animation on Nana's side: one deliberate point.
        // The animation on the target: immediate compliance.
        // It has not stopped working.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — CHURCH HAT
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 55f) return;
        wTimer          = wCooldown;
        currentMP.Value -= 55f;
        BaseHero target = FindClosestAlly(targetPos, 7f);
        if (target == null) target = this;
        float shield = (churchHatShield + abilityPower * churchHatAPScaling);
        // Shield via BuffManager
        target.buffManager?.AddBuff("ChurchHat_Shield",
            BuffType.ArmorBonus, shield / 150f, churchHatDuration);
        // STRIKE immunity for duration
        target.buffManager?.AddBuff("ChurchHat_StrikeImmune",
            BuffType.ArmorBonus, 0f, churchHatDuration);
        hatWearerId.Value = target.OwnerClientId;
        StartCoroutine(ReturnHatAfter(churchHatDuration));
        ChurchHatClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
    }
    private IEnumerator ReturnHatAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        hatWearerId.Value = ulong.MaxValue;
    }
    [ClientRpc]
    private void ChurchHatClientRpc(ulong targetNetId)
    {
        // Animation: deliberate, dignified.
        // Nana removes her church hat and places it on the ally.
        // She can survive without the hat.
        // They need it more.
        // This is the most important ability animation in her kit.
        // It needs to feel like an act of love, not a buff application.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — I'VE SEEN WORSE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc()
    {
        if (eTimer > 0f || currentMP.Value < 60f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 60f;
        Collider[] hits = Physics.OverlapSphere(transform.position, iveSeenWorseRadius);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            float dmg = (iveSeenWorseDamage + abilityPower * iveSeenWorseAPScaling)
                        * GetDamageMultiplier();
            enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
            // Fear — enemies flee away from Nana
            fearTimers[enemy.OwnerClientId] = fearDuration;
            // Slow applied after fear
            StartCoroutine(ApplyPostFearSlow(enemy));
        }
        IveSeenWorseClientRpc();
    }
    private IEnumerator ApplyPostFearSlow(BaseHero enemy)
    {
        yield return new WaitForSeconds(fearDuration);
        if (enemy == null) yield break;
        enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Slow, fearSlowDuration, fearSlowAmount, OwnerClientId);
    }
    private void TickFear()
    {
        var toRemove = new List<ulong>();
        foreach (var kvp in fearTimers)
        {
            ulong id = kvp.Key;
            fearTimers[id] -= Time.deltaTime;
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(id, out var client))
            { toRemove.Add(id); continue; }
            BaseHero enemy = client.PlayerObject?.GetComponent<BaseHero>();
            if (enemy == null || enemy.currentHP.Value <= 0f)
            { toRemove.Add(id); continue; }
            // Force movement directly away from Nana
            Vector3 fleeDir = (enemy.transform.position - transform.position).normalized;
            fleeDir.y       = 0f;
            enemy.GetComponent<CharacterController>()?.Move(
                fleeDir * fearMoveSpeed * Time.deltaTime);
            if (fearTimers[id] <= 0f) toRemove.Add(id);
        }
        foreach (var id in toRemove) fearTimers.Remove(id);
    }
    [ClientRpc]
    private void IveSeenWorseClientRpc()
    {
        // Nana surveys the situation. Is unimpressed.
        // The VFX: a brief wave of golden-white light from her.
        // The sound: her sigh. Audible across 500 units.
        // She is four foot eleven. They all run.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — MY TWO BLOCKS
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc(Vector3 targetPos)
    {
        if (rTimer > 0f || currentMP.Value < 110f) return;
        rTimer          = rCooldown;
        currentMP.Value -= 110f;
        // Zone centered near target position — but anchored, this is HER ground
        Vector3 zoneCenter = targetPos;
        StartCoroutine(TwoBlocksRoutine(zoneCenter));
        TwoBlocksSpawnClientRpc(zoneCenter);
    }
    private IEnumerator TwoBlocksRoutine(Vector3 center)
    {
        float elapsed = 0f;
        HashSet<ulong> inZone = new HashSet<ulong>();
        while (elapsed < twoBlocksDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, twoBLocksRadius);
            foreach (var col in hits)
            {
                BaseHero hero = col.GetComponent<BaseHero>();
                if (hero == null) continue;
                if (IsAlly(hero) || hero == this)
                {
                    // +40% healing bonus inside
                    hero.buffManager?.AddBuff("TwoBlocks_HealBonus",
                        BuffType.HealingBonus, allyHealingBonus, 0.3f);
                    // STRIKE nullification — no corruption debuffs inside
                    hero.buffManager?.AddBuff("TwoBlocks_StrikeNullify",
                        BuffType.ArmorBonus, 0f, 0.3f);
                }
                else if (IsEnemy(hero))
                {
                    inZone.Add(hero.OwnerClientId);
                    // Unimpressed disapproval DPS — True damage, bypasses armor
                    hero.TakeDamageServerRpc(enemyDPS * Time.deltaTime, DamageType.True);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Duration end — root all enemies still inside
        Collider[] finalHits = Physics.OverlapSphere(center, twoBLocksRadius);
        foreach (var col in finalHits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Root, endRootDuration, 0f, OwnerClientId);
        }
        TwoBlocksEndClientRpc(center);
    }
    [ClientRpc]
    private void TwoBlocksSpawnClientRpc(Vector3 center)
    {
        // Zone visual: warm amber-gold light expanding outward
        // Two block markers appear on the ground — her territory markers
        // Rocking chair outline on each edge. Potted plant.
        // The most quietly powerful visual in the game.
        // She was here before STRIKE. She will be here after.
    }
    [ClientRpc]
    private void TwoBlocksEndClientRpc(Vector3 center)
    {
        // The zone closes. The warmth fades.
        // The enemies inside discover they cannot move.
        // She is already somewhere else. Still unimpressed.
    }
    [ClientRpc]
    private void IronPastoralFoundClientRpc(ulong ironNetId)
    {
        // No announcement. No notification to either player.
        // Just a subtle warmth on Iron Pastoral's screen.
        // He grows a little better on days she's nearby.
        // Nobody discusses this.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        abilityPower = nanaAP + level.Value * 3.5f;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private BaseHero FindClosestEnemy(Vector3 pos, float range)
    {
        Collider[] hits    = Physics.OverlapSphere(pos, range);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && IsEnemy(h))
            {
                float d = Vector3.Distance(pos, col.transform.position);
                if (d < minDist) { minDist = d; closest = h; }
            }
        }
        return closest;
    }
    private BaseHero FindClosestAlly(Vector3 pos, float range)
    {
        Collider[] hits    = Physics.OverlapSphere(pos, range);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && (IsAlly(h) || h == this))
            {
                float d = Vector3.Distance(pos, col.transform.position);
                if (d < minDist) { minDist = d; closest = h; }
            }
        }
        return closest;
    }
    private void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // HUD accessors
    public float GetQCooldownRatio()   => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()   => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()   => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()   => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  HasHatEquipped()      => hatWearerId.Value == OwnerClientId;
    public ulong GetHatWearerId()      => hatWearerId.Value;
}
