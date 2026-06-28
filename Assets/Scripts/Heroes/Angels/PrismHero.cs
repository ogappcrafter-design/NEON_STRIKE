// Assets/Scripts/Heroes/Angels/PrismHero.cs
// Neon Strike — PRISM ("She Refracts The Darkness")
// Lane:    ANGELS
// Role:    Mage / Support
// Age:     Late 20s
// Background: Korean
// Faction: THE CATHEDRAL WATCH
// Stage:   2 — light refraction through her entire body.
//          Translucent in direct light.
//
// Her twin sister is Stage 4 and voluntarily so.
// PRISM is methodically dismantling every barrier between herself and a cure.
// WIDOW EIGHT is living proof it's already too late for her sister's body.
// PRISM refuses to believe it's too late for her sister's self.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — REFRACTED
//   +8% AP per ally within 600 range. Max +32% with 4 allies.
//   Alone (no allies nearby): -10% max HP per 5s, +25% damage.
//   Translucent in direct light: enemies in bright zones have 10% reduced
//   accuracy targeting her (10% miss chance on targeted abilities).
//   WIDOW EIGHT RIVALRY: If Widow Eight is on the enemy team,
//   Prism deals 15% bonus damage to her specifically. Always.
//
// [Q] LIGHT LANCE — Piercing skillshot, 7s CD, 900 range
//   Pierces ALL enemies in a line. 70 (+60% AP) magic each.
//   Reveals hit enemies 3s. Blinds 0.6s.
//
// [W] PRISM WALL — Terrain wall, 20s CD, 600 range / 500 length
//   Crystallized light wall for 3s. Blocks movement + projectiles.
//   Allies through: 80 (+60% AP) HP shield.
//   Enemies through: 80 (+60% AP) magic + 30% slow 1.5s.
//
// [E] SCATTER LIGHT — AOE disorient, 16s CD, 700 range / 350 radius
//   60 (+50% AP) magic. Enemies: 1.5s disorientation (random movement).
//   Allies in zone: all current CC reduced by 1s.
//
// [R] FIND HER — Global, 140s CD
//   Reveals ALL enemies globally for 3s.
//   Focuses beam on most-debuffed enemy (Widow Eight prioritized).
//   300 (+90% AP) magic + root 2s.
//   All allies see target's position for 8s.
//   She is always looking. This is that, mechanically.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class PrismHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Prism — Base Stats")]
    public float prismBaseAP = 72f;
    // ──  Passive — Refracted ───────────────────────────────────────────────────
    [Header("Passive — Refracted")]
    public float allyAPBonusPerAlly     = 0.08f;   // +8% AP per ally
    public float maxAllyAPBonus         = 0.32f;   // cap at +32%
    public float allyRange              = 6f;       // 600 units
    public float aloneHPDecayPct        = 0.10f;   // -10% max HP per 5s
    public float aloneHPDecayInterval   = 5f;
    public float aloneDamageBonus       = 0.25f;   // +25% damage when alone
    public float widowEightDamageBonus  = 0.15f;   // +15% to Widow Eight always
    private float aloneDecayTimer;
    private bool  isAlone;
    private BaseHero widowEightTarget;  // set at match start if Widow Eight is enemy
    // ──  Q — Light Lance ───────────────────────────────────────────────────────
    [Header("Q — Light Lance")]
    public float lanceDamage            = 70f;
    public float lanceAPScaling         = 0.60f;
    public float lanceRange             = 9f;
    public float lanceSpeed             = 22f;
    public float lanceBlindDuration     = 0.6f;
    public float lanceRevealDuration    = 3f;
    public float qCooldown              = 7f;
    // ──  W — Prism Wall ────────────────────────────────────────────────────────
    [Header("W — Prism Wall")]
    public float wallShieldAmount       = 80f;
    public float wallShieldAPScaling    = 0.60f;
    public float wallDamage             = 80f;
    public float wallDamageAPScaling    = 0.60f;
    public float wallSlowAmount         = 0.30f;
    public float wallSlowDuration       = 1.5f;
    public float wallDuration           = 3f;
    public float wallLength             = 5f;
    public float wallThickness          = 0.6f;
    public float wCooldown              = 20f;
    // ──  E — Scatter Light ─────────────────────────────────────────────────────
    [Header("E — Scatter Light")]
    public float scatterDamage          = 60f;
    public float scatterAPScaling       = 0.50f;
    public float scatterRadius          = 3.5f;
    public float disorientDuration      = 1.5f;
    public float ccReductionAmount      = 1f;      // reduce ally CC by 1s
    public float eCooldown              = 16f;
    // ──  R — Find Her ──────────────────────────────────────────────────────────
    [Header("R — Find Her")]
    public float findHerDamage          = 300f;
    public float findHerAPScaling       = 0.90f;
    public float findHerRootDuration    = 2f;
    public float findHerRevealDuration  = 3f;
    public float findHerVisionDuration  = 8f;
    public float rCooldown              = 140f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Wall tracking ─────────────────────────────────────────────────────────
    private class ActiveWall
    {
        public Vector3 center;
        public Vector3 direction;  // wall orientation
        public float   expiry;
    }
    private List<ActiveWall> activeWalls = new List<ActiveWall>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower = prismBaseAP;
        if (IsServer)
        {
            maxHP.Value     = 980f;
            currentHP.Value = 980f;
            maxMP.Value     = 510f;
            currentMP.Value = 510f;
            StartCoroutine(ScanForWidowEight());
        }
        moveSpeed   = 5.2f;
        attackRange = 6f;
    }
    private IEnumerator ScanForWidowEight()
    {
        yield return new WaitForSeconds(1.5f);
        var allHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero != null && hero.GetType().Name == nameof(WidowEightHero)
                && IsEnemy(hero))
            {
                widowEightTarget = hero;
                WidowRivalryClientRpc(); // notify Prism's player
                break;
            }
        }
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickPassive();
        TickWalls();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PASSIVE — REFRACTED
    // ─────────────────────────────────────────────────────────────────────────
    private void TickPassive()
    {
        // Count allies within range
        int allyCount = 0;
        Collider[] nearby = Physics.OverlapSphere(transform.position, allyRange);
        foreach (var col in nearby)
        {
            BaseHero ally = col.GetComponent<BaseHero>();
            if (ally != null && ally != this && IsAlly(ally)) allyCount++;
        }
        isAlone = allyCount == 0;
        // AP bonus from allies
        float allyAPBonus = Mathf.Min(allyCount * allyAPBonusPerAlly, maxAllyAPBonus);
        abilityPower = prismBaseAP * (1f + allyAPBonus);
        // Alone penalty: HP drain
        if (isAlone)
        {
            aloneDecayTimer += Time.deltaTime;
            if (aloneDecayTimer >= aloneHPDecayInterval)
            {
                aloneDecayTimer = 0f;
                float decay = maxHP.Value * aloneHPDecayPct;
                currentHP.Value = Mathf.Max(1f, currentHP.Value - decay);
            }
        }
        else
        {
            aloneDecayTimer = 0f;
        }
    }
    // ──  Damage multiplier — includes alone bonus + Widow Eight rivalry ────────
    private float GetPrismDamageMultiplier(BaseHero target = null)
    {
        float mult = GetDamageMultiplier();
        if (isAlone) mult *= (1f + aloneDamageBonus);
        if (target != null && target == widowEightTarget)
            mult *= (1f + widowEightDamageBonus);
        return mult;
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
    //  Q — LIGHT LANCE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 50f) return;
        qTimer          = qCooldown;
        currentMP.Value -= 50f;
        StartCoroutine(LightLanceRoutine(targetPos));
    }
    private IEnumerator LightLanceRoutine(Vector3 targetPos)
    {
        Vector3 dir      = (targetPos - transform.position).normalized;
        dir.y            = 0f;
        Vector3 pos      = transform.position + Vector3.up * 0.5f;
        float   traveled = 0f;
        var     alreadyHit = new HashSet<ulong>();
        LightLanceVFXClientRpc(transform.position, dir);
        while (traveled < lanceRange)
        {
            float step = lanceSpeed * Time.deltaTime;
            pos      += dir * step;
            traveled += step;
            Collider[] hits = Physics.OverlapSphere(pos, 0.5f);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                if (alreadyHit.Contains(enemy.OwnerClientId)) continue;
                alreadyHit.Add(enemy.OwnerClientId);
                float dmg = (lanceDamage + abilityPower * lanceAPScaling)
                            * GetPrismDamageMultiplier(enemy);
                enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
                // Blind
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Blind, lanceBlindDuration, 0f, OwnerClientId);
                // Reveal (handled by BuffManager flag — VisionSystem reads it)
                enemy.buffManager?.AddBuff("Prism_Revealed", BuffType.DamageBonus,
                                            0f, lanceRevealDuration);
                LanceHitVFXClientRpc(
                    enemy.GetComponent<NetworkObject>().NetworkObjectId);
            }
            yield return null;
        }
    }
    [ClientRpc] private void LightLanceVFXClientRpc(Vector3 origin, Vector3 dir) { /* Piercing light beam */ }
    [ClientRpc] private void LanceHitVFXClientRpc(ulong targetNetId)              { /* Hit flash + reveal glow */ 
}
    // ─────────────────────────────────────────────────────────────────────────
    //  W — PRISM WALL
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 65f) return;
        wTimer          = wCooldown;
        currentMP.Value -= 65f;
        // Wall faces toward target from Prism's position
        Vector3 dir   = (targetPos - transform.position).normalized;
        Vector3 wallCenter = transform.position + dir * 3f;
        var wall = new ActiveWall
        {
            center    = wallCenter,
            direction = Vector3.Cross(dir, Vector3.up).normalized,
            expiry    = Time.time + wallDuration
        };
        activeWalls.Add(wall);
        WallSpawnClientRpc(wallCenter, wall.direction, wallDuration);
    }
    private void TickWalls()
    {
        activeWalls.RemoveAll(w => Time.time > w.expiry);
        foreach (var wall in activeWalls)
        {
            // Check who's passing through this tick
            Collider[] hits = Physics.OverlapBox(
                wall.center,
                new Vector3(wallLength * 0.5f, 2f, wallThickness * 0.5f),
                Quaternion.LookRotation(wall.direction));
            foreach (var col in hits)
            {
                BaseHero hero = col.GetComponent<BaseHero>();
                if (hero == null) continue;
                if (IsAlly(hero) || hero == this)
                {
                    // Shield for allies passing through
                    float shield = (wallShieldAmount + abilityPower * wallShieldAPScaling);
                    hero.buffManager?.AddBuff("PrismWall_Shield",
                        BuffType.ArmorBonus, shield / 100f, 4f);
                }
                else if (IsEnemy(hero))
                {
                    // Damage + slow for enemies
                    float dmg = (wallDamage + abilityPower * wallDamageAPScaling)
                                * GetPrismDamageMultiplier(hero) * Time.deltaTime;
                    hero.TakeDamageServerRpc(dmg, DamageType.Magic);
                    hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, wallSlowDuration, wallSlowAmount, OwnerClientId);
                }
            }
        }
    }
    [ClientRpc]
    private void WallSpawnClientRpc(Vector3 center, Vector3 dir, float duration)
    {
        // Crystallized geometric light wall — one of Prism's signature visuals
        // Refracts the neon light of The Strip through it beautifully
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — SCATTER LIGHT
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 55f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 55f;
        Collider[] hits = Physics.OverlapSphere(targetPos, scatterRadius);
        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero == null) continue;
            if (IsEnemy(hero))
            {
                float dmg = (scatterDamage + abilityPower * scatterAPScaling)
                            * GetPrismDamageMultiplier(hero);
                hero.TakeDamageServerRpc(dmg, DamageType.Magic);
                // Disorient — Stun repurposed for random movement VFX
                hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, disorientDuration, 0f, OwnerClientId);
            }
            else if (IsAlly(hero) || hero == this)
            {
                // Reduce all current CC by 1s — partial cleanse
                // Full Cleanse is Sunday's job. This is a trim.
                StatusEffectSystem ses = hero.GetComponent<StatusEffectSystem>();
                if (ses != null && ses.HasAnyCrowdControl())
                {
                    // Apply a brief speed boost as CC reduction approximation
                    // Full CC duration modification requires StatusEffectSystem expansion
                    hero.buffManager?.AddBuff("ScatterLight_CCReduce",
                        BuffType.MoveSpeedBonus, 0f, ccReductionAmount);
                }
            }
        }
        ScatterLightVFXClientRpc(targetPos);
    }
    [ClientRpc]
    private void ScatterLightVFXClientRpc(Vector3 pos)
    {
        // Explosion of geometric light fragments
        // Beautiful. Geometric. Prism's signature aesthetic.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — FIND HER
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 120f) return;
        rTimer          = rCooldown;
        currentMP.Value -= 120f;
        StartCoroutine(FindHerRoutine());
    }
    private IEnumerator FindHerRoutine()
    {
        // Step 1: Reveal ALL enemies globally for 3s
        var allEnemies = new List<BaseHero>();
        var allHeroes  = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero != null && IsEnemy(hero))
            {
                allEnemies.Add(hero);
                hero.buffManager?.AddBuff("FindHer_Revealed", BuffType.DamageBonus,
                                           0f, findHerRevealDuration);
            }
        }
        GlobalRevealClientRpc(findHerRevealDuration);
        // Step 2: Find focus target
        // Priority: Widow Eight (always) →  most-debuffed enemy
        BaseHero focusTarget = FindFocusTarget(allEnemies);
        if (focusTarget == null) yield break;
        // Brief aim pause
        yield return new WaitForSeconds(0.5f);
        // Step 3: Focus beam — damage + root
        float dmg = (findHerDamage + abilityPower * findHerAPScaling)
                    * GetPrismDamageMultiplier(focusTarget);
        focusTarget.TakeDamageServerRpc(dmg, DamageType.Magic);
        focusTarget.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Root, findHerRootDuration, 0f, OwnerClientId);
        // Step 4: Vision on focus target for 8s — all allies can see them
        focusTarget.buffManager?.AddBuff("FindHer_Vision", BuffType.DamageBonus,
                                          0f, findHerVisionDuration);
        FindHerBeamClientRpc(
            focusTarget.GetComponent<NetworkObject>().NetworkObjectId,
            widowEightTarget != null && focusTarget == widowEightTarget);
    }
    private BaseHero FindFocusTarget(List<BaseHero> enemies)
    {
        // Widow Eight is ALWAYS prioritized if she's in the game
        if (widowEightTarget != null && widowEightTarget.currentHP.Value > 0f)
            return widowEightTarget;
        // Otherwise: most debuffs currently active
        BaseHero mostDebuffed = null;
        int      maxDebuffs   = -1;
        foreach (var enemy in enemies)
        {
            if (enemy == null || enemy.currentHP.Value <= 0f) continue;
            StatusEffectSystem ses = enemy.GetComponent<StatusEffectSystem>();
            int debuffCount = 0;
            if (ses != null)
            {
                if (ses.isRooted.Value)   debuffCount++;
                if (ses.isStunned.Value)  debuffCount++;
                if (ses.isSilenced.Value) debuffCount++;
                if (ses.isBlinded.Value)  debuffCount++;
                if (ses.isBurning.Value)  debuffCount++;
                if (ses.totalSlowAmount.Value > 0f) debuffCount++;
            }
            if (debuffCount > maxDebuffs) { maxDebuffs = debuffCount; mostDebuffed = enemy; }
        }
        return mostDebuffed;
    }
    [ClientRpc]
    private void GlobalRevealClientRpc(float duration)
    {
        // Every enemy on the map lights up for all allies
        // Prism sends light across the entire Strip looking for her sister
        // The visual should feel like a sunrise
    }
    [ClientRpc]
    private void FindHerBeamClientRpc(ulong targetNetId, bool isWidowEight)
    {
        // Focused beam strikes the target
        // isWidowEight = true: the beam has a different quality to it
        // It's not just searching. It's arriving.
        // She is always looking. This is that, mechanically.
    }
    [ClientRpc]
    private void WidowRivalryClientRpc()
    {
        if (NetworkManager.Singleton.LocalClientId != OwnerClientId) return;
        HUDManager hud = FindObjectOfType<HUDManager>();
        // Subtle notification — no fanfare, no announcement
        // Just a quiet certainty. She knows she's here.
        hud?.ShowSystemMessage("She's here.");
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        prismBaseAP  = 72f + level.Value * 4f;
        // abilityPower recalculated by TickPassive() every frame
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // HUD accessors
    public float GetQCooldownRatio()  => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()  => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()  => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()  => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  IsAlone()            => isAlone;
    public bool  HasWidowEightTarget()=> widowEightTarget != null;
    public float GetCurrentAPBonus()  => abilityPower / prismBaseAP - 1f;
}
