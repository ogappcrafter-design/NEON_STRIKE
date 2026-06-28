// Assets/Scripts/Heroes/CutieMenaces/BubblesHero.cs
// Neon Strike — BUBBLES | Skirmisher / Speedster
// Faction: THE LOST / THE REMNANTS | Corruption: Stage 2 (Hyper-speed)
// "A 22-year-old skater who documented proof of the Architecture's
//  deliberate STRIKE release. The footage is hidden in four locations."
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
// ─────────────────────────────────────────────────────────────────────────────
// BUBBLES DATA — Wire this ScriptableObject to BubblesHero in Inspector.
// Designers can tune all values here without touching code.
// ─────────────────────────────────────────────────────────────────────────────
// See BubblesAbilityData.cs for the ScriptableObject definition.
public class BubblesHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public BubblesAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// CARBONATED stacks (0-8). Built by continuous movement.
    /// Visible to all clients so UI can display them.
    /// At max stacks Kickflip range and damage are enhanced.
    /// </summary>
    public NetworkVariable<int> carbonatedStacks = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Tracks how many Footage nodes are currently active on the map.
    /// Max 4 — one for each hidden location in her lore.
    /// </summary>
    public NetworkVariable<int> activeFootageCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float moveTimer;
    private bool isGrinding;
    private bool isViral;
    // Footage node tracking (server only)
    private readonly List<Vector3> footagePositions = new List<Vector3>();
    private readonly List<Coroutine> footageCoroutines = new List<Coroutine>();
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 980f;
        float mp = data != null ? data.baseMP : 470f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 6.2f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateCarbonatedPassive();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — CARBONATED
    // Continuous movement builds stacks (max 8).
    // Stacks decay immediately when movement stops.
    // At 8 stacks: Kickflip range doubles, damage +30%, leaves neon shockwave.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateCarbonatedPassive()
    {
        var cc = GetComponent<CharacterController>();
        bool moving = cc != null && cc.velocity.magnitude > 0.4f;
        if (moving)
        {
            moveTimer += Time.deltaTime;
            // Build a stack every 0.35s of continuous movement
            if (moveTimer >= 0.35f)
            {
                moveTimer = 0f;
                if (carbonatedStacks.Value < 8)
                    carbonatedStacks.Value++;
            }
        }
        else
        {
            moveTimer = 0f;
            // Stacks drain at 2 per second when still
            if (carbonatedStacks.Value > 0 && Time.frameCount % 30 == 0)
                carbonatedStacks.Value = Mathf.Max(0, carbonatedStacks.Value - 2);
        }
        // At max stacks grant a subtle move speed bonus (Stage 2 hyper-speed)
        if (carbonatedStacks.Value >= 8)
            buffManager?.AddBuff("Carbonated_MaxStack_Speed",
                BuffType.MoveSpeedBonus, 0.12f, 0.25f);
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastKickflipServerRpc(targetPos); break;
            case 1: CastGrindServerRpc(targetPos);    break;
            case 2: CastFootageServerRpc(targetPos);  break;
            case 3: CastViralServerRpc();              break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — KICKFLIP
    // Dash toward target. Deal damage on hit.
    // At max Carbonated stacks: range doubles, damage +30%, neon shockwave on land.
    // Cooldown resets if Bubbles gets a kill during Viral (R).
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastKickflipServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.kickflipMPCost : 40f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        qTimer = data != null ? data.kickflipCooldown : 6f;
        currentMP.Value -= mpCost;
        bool maxStacks = carbonatedStacks.Value >= 8;
        StartCoroutine(Kickflip(target, maxStacks));
    }
    IEnumerator Kickflip(Vector3 target, bool enhanced)
    {
        float baseDmg   = data != null ? data.kickflipDamage : 60f;
        float baseRange = data != null ? data.kickflipRange  : 5f;
        float damage = enhanced ? baseDmg * 1.3f : baseDmg;
        float range  = enhanced ? baseRange * 2f  : baseRange;
        float speed  = range / 0.18f;
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        while (elapsed < 0.18f)
        {
            cc?.Move(dir * speed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Damage on impact
        var hits = Physics.OverlapSphere(transform.position, 2.2f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && e.OwnerClientId != OwnerClientId)
            {
                e.TakeDamageServerRpc(D(damage));
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 0.8f, 0.3f, OwnerClientId);
            }
        }
        // Enhanced shockwave at max stacks
        if (enhanced)
        {
            var shockHits = Physics.OverlapSphere(transform.position, 4f);
            foreach (var c in shockHits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e != null && e.OwnerClientId != OwnerClientId)
                    e.TakeDamageServerRpc(D(baseDmg * 0.5f));
            }
            // Consume stacks
            carbonatedStacks.Value = 0;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — GRIND
    // Dash at high speed along a path, leaving a neon trail that slows enemies.
    // Trail lasts 3 seconds. Bubbles is briefly untargetable during the grind.
    // Carbonated stacks add trail width.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastGrindServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.grindMPCost : 55f;
        if (wTimer > 0 || currentMP.Value < mpCost || isGrinding) return;
        wTimer = data != null ? data.grindCooldown : 18f;
        currentMP.Value -= mpCost;
        StartCoroutine(Grind(target));
    }
    IEnumerator Grind(Vector3 target)
    {
        isGrinding = true;
        float speed        = data != null ? data.grindSpeed    : 14f;
        float duration     = data != null ? data.grindDuration : 2f;
        float trailRadius  = 1.2f + (carbonatedStacks.Value * 0.1f);
        float trailDur     = 3f;
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        // Record trail positions
        var trailPoints = new List<Vector3>();
        while (elapsed < duration)
        {
            cc?.Move(dir * speed * Time.deltaTime);
            trailPoints.Add(transform.position);
            elapsed += Time.deltaTime;
            yield return null;
        }
        isGrinding = false;
        // Apply trail slow to enemies who step in it
        StartCoroutine(TrailEffect(trailPoints, trailRadius, trailDur));
    }
    IEnumerator TrailEffect(List<Vector3> points, float radius, float lifetime)
    {
        float elapsed = 0f;
        while (elapsed < lifetime)
        {
            foreach (var point in points)
            {
                var hits = Physics.OverlapSphere(point, radius);
                foreach (var c in hits)
                {
                    var e = c.GetComponent<BaseHero>();
                    if (e != null && e.OwnerClientId != OwnerClientId)
                        e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                            StatusEffectType.Slow, 0.5f, 0.4f, OwnerClientId);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — FOOTAGE
    // Places an invisible camera node at target location.
    // Enemies that enter the camera's cone are MARKED for 6s.
    // Marked enemies: deal 15% reduced damage and have their position
    // broadcast to all allies (vision).
    // Max 4 active nodes (one per hidden footage location in lore).
    // Activate again near a placed node to PUBLISH it — deals burst damage
    // to all currently marked enemies regardless of distance.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastFootageServerRpc(Vector3 targetPos)
    {
        float mpCost = data != null ? data.footageMPCost : 60f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        // Check if activating near existing node (PUBLISH)
        foreach (var pos in footagePositions)
        {
            if (Vector3.Distance(transform.position, pos) < 3f)
            {
                PublishFootage(pos);
                return;
            }
        }
        // Place new node
        if (activeFootageCount.Value >= 4)
        {
            // Remove oldest
            if (footagePositions.Count > 0)
                footagePositions.RemoveAt(0);
            activeFootageCount.Value--;
        }
        eTimer = data != null ? data.footageCooldown : 22f;
        currentMP.Value -= mpCost;
        footagePositions.Add(targetPos);
        activeFootageCount.Value++;
        var co = StartCoroutine(FootageNode(targetPos));
        footageCoroutines.Add(co);
    }
    IEnumerator FootageNode(Vector3 pos)
    {
        float lifetime    = data != null ? data.footageLifetime : 90f;
        float coneRadius  = data != null ? data.footageConeRadius : 6f;
        float markDur     = data != null ? data.footageMarkDuration : 6f;
        float elapsed     = 0f;
        while (elapsed < lifetime)
        {
            var hits = Physics.OverlapSphere(pos, coneRadius);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e != null && e.OwnerClientId != OwnerClientId)
                {
                    // Mark — reduces their damage output
                    e.buffManager?.AddBuff("Footage_Marked",
                        BuffType.DamageBonus, -0.15f, markDur);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        footagePositions.Remove(pos);
        if (activeFootageCount.Value > 0)
            activeFootageCount.Value--;
    }
    void PublishFootage(Vector3 nodePos)
    {
        float burstDmg = data != null ? data.footagePublishDamage : 120f;
        // Damage all currently marked enemies anywhere on map
        var allHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero.OwnerClientId == OwnerClientId) continue;
            if (hero.buffManager != null && hero.buffManager.HasBuff("Footage_Marked"))
            {
                hero.TakeDamageServerRpc(D(burstDmg));
                hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, 0.6f, 0f, OwnerClientId);
            }
        }
        // Remove published node
        footagePositions.Remove(nodePos);
        if (activeFootageCount.Value > 0)
            activeFootageCount.Value--;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — VIRAL
    // The footage goes live.
    // Bubbles gains massive movement speed for 6s.
    // Every enemy she passes through takes damage.
    // On expiry: explodes outward — damage scales with total distance traveled.
    // Killing an enemy during Viral resets Kickflip cooldown.
    // Stage 2 corruption peaks: motion blur effect, she flickers between frames.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastViralServerRpc()
    {
        float mpCost = data != null ? data.viralMPCost : 120f;
        if (rTimer > 0 || currentMP.Value < mpCost || isViral) return;
        rTimer = data != null ? data.viralCooldown : 130f;
        currentMP.Value -= mpCost;
        StartCoroutine(Viral());
    }
    IEnumerator Viral()
    {
        isViral = true;
        float duration    = data != null ? data.viralDuration     : 6f;
        float speedBonus  = data != null ? data.viralSpeedBonus    : 0.8f;
        float passDmg     = data != null ? data.viralPassDamage    : 40f;
        float explosionR  = data != null ? data.viralExplosionRadius : 20f;
        float baseExplDmg = data != null ? data.viralExplosionBaseDamage : 150f;
        buffManager?.AddBuff("Viral_Speed", BuffType.MoveSpeedBonus, speedBonus, duration);
        Vector3 startPos = transform.position;
        float elapsed    = 0f;
        var  damaged     = new HashSet<ulong>();
        while (elapsed < duration)
        {
            // Damage enemies as Bubbles passes through them
            var hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                if (damaged.Contains(e.OwnerClientId)) continue;
                damaged.Add(e.OwnerClientId);
                e.TakeDamageServerRpc(D(passDmg));
                // Kill resets Kickflip
                if (e.currentHP.Value <= 0)
                    qTimer = 0f;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Explosion — scales with distance traveled
        float distTraveled = Vector3.Distance(startPos, transform.position);
        float scaledDmg    = baseExplDmg + (distTraveled * 5f);
        var explHits = Physics.OverlapSphere(transform.position, explosionR);
        foreach (var c in explHits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            // Falloff by distance
            float dist    = Vector3.Distance(transform.position, e.transform.position);
            float falloff = Mathf.Lerp(1f, 0.4f, dist / explosionR);
            e.TakeDamageServerRpc(D(scaledDmg * falloff));
        }
        isViral = false;
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Damage multiplier. Carbonated stacks add a small bonus.
    /// </summary>
    float D(float baseDmg)
    {
        float stackBonus = 1f + (carbonatedStacks.Value * 0.012f);
        float buffMult   = buffManager?.GetDamageMultiplier() ?? 1f;
        return baseDmg * stackBonus * buffMult;
    }
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors (for UI binding) ───────────────────────────────────
    public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.kickflipCooldown : 6f) : 0f;
    public float GetWCooldownPercent() => wTimer > 0 ? wTimer / (data != null ? data.grindCooldown    : 18f) : 0f;
    public float GetECooldownPercent() => eTimer > 0 ? eTimer / (data != null ? data.footageCooldown  : 22f) : 0f;
    public float GetRCooldownPercent() => rTimer > 0 ? rTimer / (data != null ? data.viralCooldown    : 130f) : 
0f;
    public bool  IsAtMaxStacks()       => carbonatedStacks.Value >= 8;
    public bool  IsViral()             => isViral;
}
