// Assets/Scripts/Heroes/Temptresses/OracleHero.cs
// Neon Strike — ORACLE | Controller / Mage
// Faction: THE SYNDICATE | Corruption: Stage 3 (Ancestral interface)
// "A power broker with silver eyes and unknown true allegiances."
//
// SHE ALREADY KNOWS.
//
// Design Notes:
// Oracle is the only character in any MOBA who targets where you WILL be,
// not where you are.
// Her Stage 3 corruption — ancestral interface — gives her silver eyes
// that process futures in real time. Ghost projections of enemy positions
// 1.5 seconds ahead drift at the edges of her vision constantly.
// She doesn't dodge attacks. She simply isn't where they land.
// Her CEANAME on record with The Architecture: 78-A KNOWN.
// They have a file on her.
// She has a file on them.
// Hers is more complete.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class OracleHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public OracleAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// Whether THE KNOWING is currently active.
    /// During it: all enemies visible, ghost projections extended to 3s.
    /// </summary>
    public NetworkVariable<bool> knowingActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Number of enemies currently "filed" — Oracle has tracked them
    /// long enough to predict their behavior patterns.
    /// Each filed enemy grants a small bonus to Oracle's abilities against them.
    /// </summary>
    public NetworkVariable<int> filedEnemies = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // Ghost projection system (server only)
    // Tracks recent velocity of each enemy for prediction
    private readonly Dictionary<ulong, Vector3[]> enemyVelocityHistory
        = new Dictionary<ulong, Vector3[]>();
    private readonly Dictionary<ulong, Vector3> enemyLastPos
        = new Dictionary<ulong, Vector3>();
    private readonly Dictionary<ulong, float> filingTimers
        = new Dictionary<ulong, float>();
    private float projectionSampleTimer;
    private const int VELOCITY_SAMPLES = 15; // 15 samples × 0.1s = 1.5s history
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 960f;
        float mp = data != null ? data.baseMP : 520f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 5.4f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateGhostProjections();
        UpdateFilingSystem();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — SHE ALREADY KNOWS
    //
    // THE GHOST PROJECTION SYSTEM:
    // The most important passive in Neon Strike.
    // This has never been done in a MOBA.
    //
    // Oracle's ancestral interface continuously processes enemy movement data.
    // Every 0.1 seconds, she records each visible enemy's position.
    // Using the last 15 samples (1.5 seconds of history), she calculates
    // their average velocity and projects where they will be 1.5 seconds
    // from now.
    //
    // MECHANICAL EFFECT:
    // When Oracle casts an ability, the targeting system uses the
    // PREDICTED POSITION instead of the current position.
    //
    //   - If the enemy moves as predicted: full damage and effects apply.
    //   - If the enemy takes an unexpected action (ability cast, sudden stop,
    //     dash): the prediction deviates. Damage reduced by 25%.
    //
    // This means skilled Oracle players read enemy patterns to guarantee
    // full damage. Enemies who move erratically are harder to predict.
    // Enemies who move predictably are completely at her mercy.
    //
    // FILING SYSTEM:
    // Enemies Oracle has maintained vision of for 30+ cumulative seconds
    // are "filed." Filed enemies receive a permanent 10% damage vulnerability
    // from Oracle specifically. She's catalogued everything about them.
    //
    // THE KNOWING enhances prediction to 3 seconds into the future.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateGhostProjections()
    {
        projectionSampleTimer += Time.deltaTime;
        if (projectionSampleTimer < 0.1f) return;
        projectionSampleTimer = 0f;
        float visionRadius = data != null ? data.visionRadius : 12f;
        var nearby = Physics.OverlapSphere(transform.position, visionRadius);
        foreach (var c in nearby)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            ulong id = e.OwnerClientId;
            Vector3 currentPos = e.transform.position;
            // Initialize tracking
            if (!enemyVelocityHistory.ContainsKey(id))
            {
                enemyVelocityHistory[id] = new Vector3[VELOCITY_SAMPLES];
                enemyLastPos[id] = currentPos;
            }
            // Calculate velocity this frame
            Vector3 velocity = (currentPos - enemyLastPos[id]) / 0.1f;
            enemyLastPos[id] = currentPos;
            // Shift velocity history
            var history = enemyVelocityHistory[id];
            for (int i = history.Length - 1; i > 0; i--)
                history[i] = history[i - 1];
            history[0] = velocity;
        }
    }
    void UpdateFilingSystem()
    {
        float visionRadius = data != null ? data.visionRadius : 12f;
        float fileTime     = data != null ? data.filingThreshold : 30f;
        var nearby = Physics.OverlapSphere(transform.position, visionRadius);
        int filed = 0;
        foreach (var c in nearby)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            ulong id = e.OwnerClientId;
            if (!filingTimers.ContainsKey(id)) filingTimers[id] = 0f;
            filingTimers[id] += Time.deltaTime;
            if (filingTimers[id] >= fileTime)
            {
                filed++;
                // Apply filing vulnerability
                e.buffManager?.AddBuff("Oracle_Filed",
                    BuffType.DamageBonus,
                    -(data != null ? data.filingVulnerability : 0.1f),
                    0.5f);
            }
        }
        filedEnemies.Value = filed;
    }
    /// <summary>
    /// Returns the predicted position of an enemy 1.5s (or 3s during Knowing) in the future.
    /// Falls back to current position if not enough data.
    /// </summary>
    Vector3 PredictPosition(BaseHero enemy)
    {
        ulong id = enemy.OwnerClientId;
        if (!enemyVelocityHistory.ContainsKey(id))
            return enemy.transform.position;
        var history = enemyVelocityHistory[id];
        Vector3 avgVelocity = Vector3.zero;
        int validSamples = 0;
        foreach (var v in history)
        {
            if (v != Vector3.zero) { avgVelocity += v; validSamples++; }
        }
        if (validSamples == 0) return enemy.transform.position;
        avgVelocity /= validSamples;
        float predictTime = knowingActive.Value
            ? (data != null ? data.knowingPredictTime : 3f)
            : (data != null ? data.standardPredictTime : 1.5f);
        return enemy.transform.position + (avgVelocity * predictTime);
    }
    /// <summary>
    /// Returns true if the target actually ended up near the predicted position.
    /// Used to determine full vs reduced damage.
    /// </summary>
    bool PredictionWasAccurate(BaseHero enemy, Vector3 predictedPos)
    {
        float threshold = data != null ? data.predictionAccuracyThreshold : 2f;
        return Vector3.Distance(enemy.transform.position, predictedPos) <= threshold;
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastSilverGazeServerRpc(targetPos);   break;
            case 1: CastAncestralServerRpc(targetPos);    break;
            case 2: CastAlreadyWrittenServerRpc(targetPos); break;
            case 3: CastTheKnowingServerRpc();            break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — SILVER GAZE
    // Oracle fires a projectile toward a predicted enemy position.
    // The projectile travels to the predicted location — not the current one.
    // If the enemy is where Oracle expected: full damage + slow.
    // If they moved unexpectedly: 75% damage, no slow.
    // She doesn't miss. She just occasionally overestimates their intelligence.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastSilverGazeServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.gazeMPCost : 50f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        qTimer = data != null ? data.gazeCooldown : 8f;
        currentMP.Value -= mpCost;
        // Find nearest enemy to target
        BaseHero nearest = FindNearestEnemyTo(target, 3f);
        if (nearest == null) return;
        Vector3 predicted = PredictPosition(nearest);
        StartCoroutine(SilverGaze(nearest, predicted));
    }
    IEnumerator SilverGaze(BaseHero enemy, Vector3 predictedPos)
    {
        float travelTime = data != null ? data.gazeTravelTime : 0.3f;
        float baseDmg    = data != null ? data.gazeDamage     : 50f;
        float slowDur    = data != null ? data.gazeSlowDur    : 2f;
        float slowAmt    = data != null ? data.gazeSlowAmt    : 0.45f;
        // Projectile travels to predicted position
        GazeProjectileClientRpc(enemy.NetworkObjectId, predictedPos);
        yield return new WaitForSeconds(travelTime);
        // Check if prediction was accurate
        bool accurate = PredictionWasAccurate(enemy, predictedPos);
        float finalDmg = accurate ? baseDmg : baseDmg * 0.75f;
        float filedMult = FiledMultiplier(enemy.OwnerClientId);
        enemy.TakeDamageServerRpc(D(finalDmg * filedMult));
        if (accurate)
            enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Slow, slowDur, slowAmt, OwnerClientId);
        GazeResultClientRpc(enemy.NetworkObjectId, accurate);
    }
    [ClientRpc]
    void GazeProjectileClientRpc(ulong targetId, Vector3 predictedPos)
    {
        // Spawn silver eye projectile VFX traveling toward predicted position
        // Shows ghost image of where Oracle expects the enemy to be
    }
    [ClientRpc]
    void GazeResultClientRpc(ulong targetId, bool accurate)
    {
        // Accurate hit: bright silver flash
        // Inaccurate: dimmer impact
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — ANCESTRAL CALL
    // Oracle places a ghost trap at an enemy's predicted position.
    // The trap is invisible to the enemy for 2 seconds.
    // If the enemy steps into the trap (which Oracle predicted they would):
    //   - Rooted for 1.5 seconds
    //   - Damaged
    //   - Their position broadcast to all Oracle's allies for 5 seconds
    // The trap follows the predicted path for 0.5 seconds before anchoring.
    // "She doesn't lay traps. She places appointments."
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastAncestralServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.ancestralMPCost : 65f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        wTimer = data != null ? data.ancestralCooldown : 18f;
        currentMP.Value -= mpCost;
        BaseHero nearest = FindNearestEnemyTo(target, 3f);
        if (nearest == null) return;
        Vector3 predicted = PredictPosition(nearest);
        StartCoroutine(AncestralTrap(nearest, predicted));
    }
    IEnumerator AncestralTrap(BaseHero enemy, Vector3 trapPos)
    {
        float trapLifetime  = data != null ? data.ancestralTrapLifetime : 3f;
        float dmg           = data != null ? data.ancestralDamage       : 70f;
        float rootDur       = data != null ? data.ancestralRootDur      : 1.5f;
        float triggerRadius = data != null ? data.ancestralTriggerRadius : 1.5f;
        float filedMult     = FiledMultiplier(enemy.OwnerClientId);
        AncestralTrapClientRpc(trapPos);
        float elapsed = 0f;
        while (elapsed < trapLifetime)
        {
            // Check if anyone stepped on the trap
            var hits = Physics.OverlapSphere(trapPos, triggerRadius);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                e.TakeDamageServerRpc(D(dmg * filedMult));
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Root, rootDur, 0f, OwnerClientId);
                // Broadcast position to all allies
                AncestralRevealClientRpc(e.NetworkObjectId);
                yield break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    [ClientRpc]
    void AncestralTrapClientRpc(Vector3 pos)
    {
        // Faint silver shimmer at trap location — visible only to Oracle's team
    }
    [ClientRpc]
    void AncestralRevealClientRpc(ulong targetId)
    {
        // Briefly show enemy position to all allies
        // Silver outline on enemy model for 5 seconds
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — ALREADY WRITTEN
    // Oracle repositions HERSELF to the predicted position of a nearby enemy.
    // She goes where they will be. Arrives before them.
    // On arrival: damages and silences the enemy when they reach that position.
    // If the enemy was already there (she predicted perfectly):
    //   bonus damage. She landed in the exact moment she foresaw.
    // The most disorienting ability in the game — suddenly Oracle is
    // standing where you were trying to go.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastAlreadyWrittenServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.writtenMPCost : 60f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.writtenCooldown : 20f;
        currentMP.Value -= mpCost;
        BaseHero nearest = FindNearestEnemyTo(target, 8f);
        if (nearest == null) return;
        Vector3 predicted = PredictPosition(nearest);
        StartCoroutine(AlreadyWritten(nearest, predicted));
    }
    IEnumerator AlreadyWritten(BaseHero enemy, Vector3 destination)
    {
        float baseDmg   = data != null ? data.writtenDamage      : 80f;
        float silenceDur = data != null ? data.writtenSilenceDur  : 1.2f;
        float filedMult  = FiledMultiplier(enemy.OwnerClientId);
        // Teleport Oracle to predicted position
        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
            transform.position = destination;
            cc.enabled = true;
        }
        AlreadyWrittenClientRpc(destination);
        yield return new WaitForSeconds(0.15f);
        // Check if enemy is here (perfect prediction) or arrives here
        bool perfectPrediction = PredictionWasAccurate(enemy, destination);
        float finalDmg = perfectPrediction ? baseDmg * 1.25f : baseDmg;
        enemy.TakeDamageServerRpc(D(finalDmg * filedMult));
        enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Silence, silenceDur, 0f, OwnerClientId);
        if (perfectPrediction)
            AlreadyWrittenPerfectClientRpc();
    }
    [ClientRpc]
    void AlreadyWrittenClientRpc(Vector3 destination)
    {
        // Silver displacement VFX — Oracle vanishes and reappears
        GetComponent<Animator>()?.SetTrigger("AlreadyWritten");
    }
    [ClientRpc]
    void AlreadyWrittenPerfectClientRpc()
    {
        // Extra silver flash — perfect prediction acknowledged
        GetComponent<Animator>()?.SetTrigger("AlreadyWrittenPerfect");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — THE KNOWING
    // Oracle opens her ancestral interface fully.
    //
    // For 5 seconds: all enemies on the entire map are visible to Oracle
    // and all her allies — including NON.
    // Ghost projections extend to 3 seconds into the future.
    // Every enemy ability cooldown is visible to Oracle's team.
    //
    // On expiry: Oracle detonates the accumulated future-knowledge —
    // dealing damage to every enemy on the map that Oracle had vision of
    // during THE KNOWING.
    //
    // "She doesn't predict the future. She reads it.
    //  There is a difference. Prediction is a guess.
    //  Reading is knowledge that already existed."
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastTheKnowingServerRpc()
    {
        float mpCost = data != null ? data.knowingMPCost : 120f;
        if (rTimer > 0 || currentMP.Value < mpCost || knowingActive.Value) return;
        rTimer = data != null ? data.knowingCooldown : 140f;
        currentMP.Value -= mpCost;
        StartCoroutine(TheKnowing());
    }
    IEnumerator TheKnowing()
    {
        knowingActive.Value = true;
        float duration  = data != null ? data.knowingDuration  : 5f;
        float detonDmg  = data != null ? data.knowingDetonDamage : 200f;
        float detonR    = data != null ? data.knowingDetonRadius : 15f;
        // Global vision buff for all allies
        buffManager?.AddBuff("Knowing_DamageBonus",
            BuffType.DamageBonus, 0.2f, duration);
        TheKnowingActivateClientRpc();
        // Track enemies seen during Knowing for detonation
        var seenDuringKnowing = new HashSet<ulong>();
        float elapsed = 0f;
        while (elapsed < duration)
        {
            var allHeroes = FindObjectsOfType<BaseHero>();
            foreach (var hero in allHeroes)
            {
                if (hero.OwnerClientId == OwnerClientId) continue;
                seenDuringKnowing.Add(hero.OwnerClientId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        knowingActive.Value = false;
        // Detonate — damages all enemies seen during Knowing
        var finalHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in finalHeroes)
        {
            if (!seenDuringKnowing.Contains(hero.OwnerClientId)) continue;
            if (hero.OwnerClientId == OwnerClientId) continue;
            float filedMult = FiledMultiplier(hero.OwnerClientId);
            hero.TakeDamageServerRpc(D(detonDmg * filedMult));
        }
        TheKnowingDetonateClientRpc();
    }
    [ClientRpc]
    void TheKnowingActivateClientRpc()
    {
        // Silver eye VFX on Oracle
        // Global minimap pulse — silver wash over entire map
        // All enemy positions visible on minimap including NON
        GetComponent<Animator>()?.SetTrigger("TheKnowing");
    }
    [ClientRpc]
    void TheKnowingDetonateClientRpc()
    {
        // Silver detonation wave visible globally
        // All ghost projection VFX burst simultaneously
        GetComponent<Animator>()?.SetTrigger("TheKnowingDetonate");
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    BaseHero FindNearestEnemyTo(Vector3 pos, float radius)
    {
        var hits = Physics.OverlapSphere(pos, radius);
        BaseHero nearest = null;
        float nearestDist = Mathf.Infinity;
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            float dist = Vector3.Distance(pos, e.transform.position);
            if (dist < nearestDist) { nearestDist = dist; nearest = e; }
        }
        return nearest;
    }
    /// <summary>
    /// Bonus damage multiplier against filed enemies.
    /// </summary>
    float FiledMultiplier(ulong enemyId)
    {
        float fileTime = data != null ? data.filingThreshold : 30f;
        if (filingTimers.ContainsKey(enemyId) && filingTimers[enemyId] >= fileTime)
            return 1f + (data != null ? data.filingVulnerability : 0.1f);
        return 1f;
    }
    float D(float baseDmg) => baseDmg * (buffManager?.GetDamageMultiplier() ?? 1f);
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public float GetQCooldownPercent()  => qTimer > 0 ? qTimer / (data != null ? data.gazeCooldown      : 8f)   : 
0f;
    public float GetWCooldownPercent()  => wTimer > 0 ? wTimer / (data != null ? data.ancestralCooldown : 18f)  : 
0f;
    public float GetECooldownPercent()  => eTimer > 0 ? eTimer / (data != null ? data.writtenCooldown   : 20f)  : 
0f;
    public float GetRCooldownPercent()  => rTimer > 0 ? rTimer / (data != null ? data.knowingCooldown   : 140f) : 
0f;
    public bool  IsKnowingActive()      => knowingActive.Value;
    public int   GetFiledEnemies()      => filedEnemies.Value;
    /// <summary>
    /// Exposes predicted position for UI ghost rendering on Oracle's client.
    /// Called by the minimap/HUD system to display ghost projections.
    /// </summary>
    public Vector3 GetPredictedPosition(BaseHero enemy)
        => PredictPosition(enemy);
}
