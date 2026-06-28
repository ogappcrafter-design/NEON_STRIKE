// Assets/Scripts/Heroes/DarkMysteries/VoidHero.cs
// Neon Strike — VOID | Assassin / Duelist
// Faction: THE SYNDICATE | Corruption: Stage 4 (Unknown physics)
// "A triple agent whose true loyalty is the central mystery of his file."
//
// He faces you. His silhouette faces somewhere else.
// His shadow falls in a direction that doesn't match the light source.
// Physics doesn't apply to him correctly.
// This has been true for longer than anyone has known him.
// Nobody knows who he works for.
// That includes the people paying him.
//
// ───  CONTRACT SYSTEM ─────────────────────────────────────────────────────────
// Void holds one of three active contracts at a time.
// Each contract changes his passive bonus, his W mark effect, and his ultimate.
// Visible to own team. Hidden from enemies.
//
// CONTRACT 0 — THE ARCHITECTURE: Damage bonus. Execution ultimate.
// CONTRACT 1 — THE SYNDICATE:    Neon generation. Multi-target stealth ultimate.
// CONTRACT 2 — THE REMNANTS:     Armor bonus. Protective AoE ultimate.
//
// SWITCH: Once per match, Void can switch his active contract mid-game.
// Enemies see a brief visual tell when this happens.
// Switching represents the moment he changes sides.
// Nobody knows if that moment is real.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class VoidHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public VoidAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// Active contract (0=Architecture, 1=Syndicate, 2=Remnants).
    /// Assigned at match start. Switchable once per match.
    /// Hidden from enemy team — they see the effects but not the source.
    /// </summary>
    public NetworkVariable<int> activeContract = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Void has used his contract switch this match.
    /// Once used, the new contract is permanent for the match.
    /// </summary>
    public NetworkVariable<bool> contractSwitchUsed = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Void is currently in stealth.
    /// Enemies cannot target Void while this is true.
    /// Vision abilities cannot reveal Void in stealth.
    /// </summary>
    public NetworkVariable<bool> inStealth = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether WHICH SIDE ultimate is currently active.
    /// </summary>
    public NetworkVariable<bool> ultimateActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// The enemy currently marked by CONTRACT MARK.
    /// ulong.MaxValue = no target marked.
    /// </summary>
    public NetworkVariable<ulong> markedTarget = new NetworkVariable<ulong>(
        ulong.MaxValue,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float stealthTimer;
    private bool  breakStealthBonus; // Flags next ability after stealth for bonus
    // Physics uncertainty passive tracking
    private float physicsCheckTimer;
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        // Assign random starting contract
        int contract = UnityEngine.Random.Range(0, 3);
        activeContract.Value = contract;
        float hp = data != null ? data.baseHP : 1060f;
        float mp = data != null ? data.baseMP : 460f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 6.0f;
        // Apply initial contract passive
        ApplyContractPassive(contract);
        ContractAssignedClientRpc(contract);
    }
    void ApplyContractPassive(int contract)
    {
        // Remove all existing contract buffs first
        buffManager?.RemoveBuff("Contract_Arch");
        buffManager?.RemoveBuff("Contract_Synd");
        buffManager?.RemoveBuff("Contract_Remn");
        switch (contract)
        {
            case 0: // Architecture — damage bonus
                buffManager?.AddPermanentBuff("Contract_Arch",
                    BuffType.DamageBonus,
                    data != null ? data.archDamageBonus : 0.15f);
                break;
            case 1: // Syndicate — Neon generation bonus
                buffManager?.AddPermanentBuff("Contract_Synd",
                    BuffType.NeonGenerationBonus,
                    data != null ? data.syndNeonBonus : 0.10f);
                break;
            case 2: // Remnants — armor bonus
                buffManager?.AddPermanentBuff("Contract_Remn",
                    BuffType.ArmorBonus,
                    data != null ? data.remnArmorBonus : 0.08f);
                break;
        }
    }
    [ClientRpc]
    void ContractAssignedClientRpc(int contract)
    {
        string[] names = { "THE ARCHITECTURE", "THE SYNDICATE", "THE REMNANTS" };
        // Show to own team only — enemy sees nothing
        Debug.Log($"[VOID] Active contract: {names[contract]}. " +
                  "Nobody knows if this is his real answer.");
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateUnknownPhysics();
        UpdateStealthTimer();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — UNKNOWN PHYSICS
    //
    // Stage 4 corruption doesn't follow known patterns for Void.
    // His readings have never been consistent.
    // Physically: shadows wrong. Silhouette wrong.
    // Mechanically:
    //
    // 1. PHYSICS UNCERTAINTY (Passive Dodge):
    //    Every 2 seconds, a physics check runs.
    //    If Void is not in stealth and not in combat:
    //    incoming damage has a 15% chance to "phase through" him.
    //    This is not a skill — it's his corruption being unpredictable.
    //    There's no visual tell for the attacker. The damage just doesn't land.
    //
    // 2. STEALTH IMPERVIOUSNESS:
    //    Standard vision abilities (wards, scans, Oracle's Knowing)
    //    cannot reveal Void while he's in stealth.
    //    He's not hiding. Physics is simply inconsistent about where he is.
    //    Exception: The Archivist's filing system still tracks him.
    //    Data is more reliable than light.
    //
    // 3. CONTRACT BONUS (Persistent):
    //    The active contract's passive bonus applies at all times.
    //    See CONTRACT SYSTEM above.
    //
    // 4. SHADOW WRONG (Visual Only):
    //    Void's shadow falls in the wrong direction.
    //    This is rendered client-side with an inverted shadow vector.
    //    No mechanical effect. Just unsettling.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateUnknownPhysics()
    {
        physicsCheckTimer += Time.deltaTime;
        if (physicsCheckTimer < 2f) return;
        physicsCheckTimer = 0f;
        // Physics uncertainty is always running — handled in TakeDamage override
    }
    void UpdateStealthTimer()
    {
        if (!inStealth.Value) return;
        stealthTimer -= Time.deltaTime;
        if (stealthTimer <= 0f)
            ExitStealth();
    }
    public override void TakeDamageServerRpc(float amount)
    {
        // Physics uncertainty dodge
        float dodgeChance = data != null ? data.physicsUncertaintyChance : 0.15f;
        if (!inStealth.Value && Random.value < dodgeChance)
        {
            PhysicsUncertaintyClientRpc();
            return; // Damage phases through
        }
        // Taking damage breaks stealth
        if (inStealth.Value)
            ExitStealth();
        base.TakeDamageServerRpc(amount);
    }
    [ClientRpc]
    void PhysicsUncertaintyClientRpc()
    {
        // Brief shadow flicker — the only tell that the dodge happened
        // Attacker's client sees nothing. Void's client sees a brief shimmer.
        GetComponent<Animator>()?.SetTrigger("PhysicsUncertainty");
    }
    void EnterStealth(float duration)
    {
        inStealth.Value = true;
        stealthTimer    = duration;
        breakStealthBonus = true;
        float speedBonus = data != null ? data.stealthSpeedBonus : 0.2f;
        buffManager?.AddBuff("Void_Stealth_Speed", BuffType.MoveSpeedBonus, speedBonus, duration);
        StealthChangeClientRpc(true);
    }
    void ExitStealth()
    {
        inStealth.Value = false;
        stealthTimer    = 0f;
        buffManager?.RemoveBuff("Void_Stealth_Speed");
        StealthChangeClientRpc(false);
    }
    [ClientRpc]
    void StealthChangeClientRpc(bool entering)
    {
        GetComponent<Animator>()?.SetTrigger(entering ? "EnterStealth" : "ExitStealth");
    }
    // ───  CONTRACT SWITCH ─────────────────────────────────────────────────────
    /// <summary>
    /// Switches Void's active contract. Once per match.
    /// New contract is random from the remaining two.
    /// Brief visual tell on all clients — enemies see him flicker.
    /// </summary>
    [ServerRpc]
    public void SwitchContractServerRpc()
    {
        if (contractSwitchUsed.Value) return;
        contractSwitchUsed.Value = true;
        // Switch to one of the other two contracts
        int current = activeContract.Value;
        var options = new List<int> { 0, 1, 2 };
        options.Remove(current);
        int newContract = options[UnityEngine.Random.Range(0, options.Count)];
        activeContract.Value = newContract;
        ApplyContractPassive(newContract);
        ContractSwitchClientRpc(current, newContract);
    }
    [ClientRpc]
    void ContractSwitchClientRpc(int oldContract, int newContract)
    {
        // Brief full-body flicker visible to ALL players
        // Enemy doesn't know what changed. Just that something did.
        GetComponent<Animator>()?.SetTrigger("ContractSwitch");
        Debug.Log($"[VOID] Contract switched. From {oldContract} to {newContract}. " +
                  "Is this the real one?");
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastVoidStepServerRpc(targetPos);     break;
            case 1: CastContractMarkServerRpc(targetPos); break;
            case 2: CastSilentApproachServerRpc(targetPos); break;
            case 3: CastWhichSideServerRpc(targetPos);    break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — VOID STEP
    // Blink to target position. Enter stealth for 2.5 seconds.
    // While in stealth: +20% move speed, cannot be targeted.
    // Breaking stealth by casting any ability: next ability deals +25% damage.
    // Double cast — if Q is cast again while in stealth:
    //   Void blinks back to where he was before the first Void Step.
    //   This is a retreat tool. He steps into the void and steps back out.
    // ─────────────────────────────────────────────────────────────────────────
    private Vector3 preStepPosition;
    private bool    canDoubleBlink;
    [ServerRpc]
    public void CastVoidStepServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.voidStepMPCost : 50f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        // Double blink — return to pre-step position
        if (inStealth.Value && canDoubleBlink)
        {
            canDoubleBlink = false;
            ExitStealth();
            var ccR = GetComponent<CharacterController>();
            if (ccR != null) { ccR.enabled = false; transform.position = preStepPosition; ccR.enabled = true; }
            VoidStepClientRpc(preStepPosition, true);
            qTimer = data != null ? data.voidStepCooldown * 0.5f : 5f; // Reduced CD for double
            return;
        }
        qTimer = data != null ? data.voidStepCooldown : 10f;
        currentMP.Value -= mpCost;
        preStepPosition = transform.position;
        canDoubleBlink  = true;
        // Blink
        var cc = GetComponent<CharacterController>();
        if (cc != null) { cc.enabled = false; transform.position = target; cc.enabled = true; }
        float stealthDur = data != null ? data.voidStepStealthDur : 2.5f;
        EnterStealth(stealthDur);
        VoidStepClientRpc(target, false);
    }
    [ClientRpc]
    void VoidStepClientRpc(Vector3 destination, bool returning)
    {
        GetComponent<Animator>()?.SetTrigger(returning ? "VoidReturn" : "VoidStep");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — CONTRACT MARK
    // Places a mark on the target. Mark lasts 6 seconds.
    // If the marked target dies while marked: Void Step (Q) resets.
    // The mark effect varies by contract:
    //
    //   CONTRACT 0 (ARCHITECTURE):
    //   Mark reduces target's armor by 20%.
    //   Void's attacks against marked target deal true damage (25% of hits).
    //
    //   CONTRACT 1 (SYNDICATE):
    //   Mark applies a Neon drain — steals gold from target over time.
    //   Also slows target by 25%.
    //
    //   CONTRACT 2 (REMNANTS):
    //   Mark reveals target to all allies for the duration.
    //   Void gains a small shield when mark is applied.
    //   On marked target death: all nearby allies gain a brief move speed boost.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastContractMarkServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.markMPCost : 60f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        wTimer = data != null ? data.markCooldown : 18f;
        currentMP.Value -= mpCost;
        // Break stealth for bonus
        bool hadBonus = breakStealthBonus && inStealth.Value;
        if (inStealth.Value) ExitStealth();
        breakStealthBonus = false;
        var hits = Physics.OverlapSphere(target, data != null ? data.markRadius : 8f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            // Clear previous mark
            if (markedTarget.Value != ulong.MaxValue) ClearMark();
            markedTarget.Value = e.OwnerClientId;
            float bonus = hadBonus ? 1.25f : 1f;
            ApplyContractMark(e, bonus);
            StartCoroutine(MonitorMark(e));
            break;
        }
    }
    void ApplyContractMark(BaseHero target, float damageBonus)
    {
        float dur = data != null ? data.markDuration : 6f;
        switch (activeContract.Value)
        {
            case 0: // Architecture — armor reduction
                target.buffManager?.AddBuff("Void_Mark_Arch_Armor",
                    BuffType.ArmorBonus,
                    -(data != null ? data.archMarkArmorReduction : 0.2f), dur);
                target.TakeDamageServerRpc(D(40f * damageBonus));
                break;
            case 1: // Syndicate — slow + Neon drain
                target.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, dur,
                    data != null ? data.syndMarkSlow : 0.25f, OwnerClientId);
                target.TakeDamageServerRpc(D(35f * damageBonus));
                StartCoroutine(NeonDrain(target, dur));
                break;
            case 2: // Remnants — reveal + shield
                target.buffManager?.AddBuff("Void_Mark_Remn_Reveal",
                    BuffType.DamageBonus, 0f, dur); // Tag for minimap system
                buffManager?.AddBuff("Void_Mark_Remn_Shield",
                    BuffType.ArmorBonus,
                    data != null ? data.remnMarkShield : 0.15f, dur);
                target.TakeDamageServerRpc(D(30f * damageBonus));
                MarkRevealClientRpc(target.NetworkObjectId, dur);
                break;
        }
    }
    IEnumerator NeonDrain(BaseHero target, float duration)
    {
        float dps   = data != null ? data.syndMarkNeonDPS : 8f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null || target.currentHP.Value <= 0) yield break;
            target.TakeDamageServerRpc(dps * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    IEnumerator MonitorMark(BaseHero target)
    {
        float dur = data != null ? data.markDuration : 6f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (target == null || target.currentHP.Value <= 0)
            {
                // Marked target died — reset Q
                qTimer = 0f;
                canDoubleBlink = true;
                MarkKillClientRpc();
                // Remnants bonus on kill
                if (activeContract.Value == 2)
                {
                    var nearby = Physics.OverlapSphere(transform.position, 8f);
                    foreach (var c in nearby)
                    {
                        var a = c.GetComponent<BaseHero>();
                        if (a != null && a.OwnerClientId == OwnerClientId)
                            a.buffManager?.AddBuff("Void_RemntKill_Speed",
                                BuffType.MoveSpeedBonus, 0.2f, 3f);
                    }
                }
                yield break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        ClearMark();
    }
    void ClearMark() { markedTarget.Value = ulong.MaxValue; }
    [ClientRpc] void MarkRevealClientRpc(ulong targetId, float duration)
    { /* MinimapManager reveals target to own team */ }
    [ClientRpc] void MarkKillClientRpc()
    { GetComponent<Animator>()?.SetTrigger("MarkKill"); }
    // ─────────────────────────────────────────────────────────────────────────
    // E — SILENT APPROACH
    // Dash toward target. Deal damage on arrival.
    // If approaching from stealth: +30% damage, target is briefly silenced.
    // If the target is CONTRACT MARKED:
    //   Contract 0 — additional true damage burst
    //   Contract 1 — applies a second slow and steals a small amount of HP
    //   Contract 2 — heals Void for a portion of damage dealt
    // Breaking stealth with this ability triggers the break-stealth bonus.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastSilentApproachServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.approachMPCost : 45f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.approachCooldown : 14f;
        currentMP.Value -= mpCost;
        bool fromStealth = inStealth.Value;
        bool hadBonus    = breakStealthBonus && fromStealth;
        if (fromStealth) ExitStealth();
        breakStealthBonus = false;
        StartCoroutine(SilentApproach(target, fromStealth, hadBonus));
    }
    IEnumerator SilentApproach(Vector3 target, bool fromStealth, bool bonus)
    {
        float baseDmg = data != null ? data.approachDamage : 95f;
        float mult    = fromStealth ? 1.3f : 1f;
        if (bonus) mult *= 1.25f;
        yield return StartCoroutine(Dash(target,
            data != null ? data.approachDashDur : 0.15f,
            data != null ? data.approachDashSpd : 6f));
        var hits = Physics.OverlapSphere(transform.position, 2f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(baseDmg * mult));
            if (fromStealth)
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Silence,
                    data != null ? data.approachStealthSilence : 0.8f,
                    0f, OwnerClientId);
            // Contract mark bonus
            if (e.OwnerClientId == markedTarget.Value)
                ApplyApproachMarkBonus(e, baseDmg * mult);
            break;
        }
    }
    void ApplyApproachMarkBonus(BaseHero target, float baseDmg)
    {
        float trueDmg = data != null ? data.archApproachTrueDmg : 50f;
        float lifesteal = data != null ? data.remnApproachLifesteal : 0.3f;
        switch (activeContract.Value)
        {
            case 0: // Architecture — true damage burst (bypasses armor)
                target.currentHP.Value = Mathf.Max(0f,
                    target.currentHP.Value - trueDmg);
                break;
            case 1: // Syndicate — lifesteal + secondary slow
                Heal(baseDmg * 0.2f);
                target.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 2f, 0.4f, OwnerClientId);
                break;
            case 2: // Remnants — heal self
                Heal(baseDmg * lifesteal);
                break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — WHICH SIDE
    // Void's ultimate. Completely different based on active contract.
    // The question enemies are always asking.
    // He doesn't answer.
    //
    //   CONTRACT 0 (ARCHITECTURE — EXTRACTION):
    //   Void targets a single enemy. If they are below 40% HP: executes them.
    //   If above 40% HP: deals massive single-target damage and teleports
    //   Void behind them.
    //
    //   CONTRACT 1 (SYNDICATE — VANISHING ACT):
    //   Void enters deep stealth for 5 seconds — immune to vision reveal.
    //   Then reappears at a chosen location, dealing damage to all enemies
    //   within a wide radius. Each enemy hit generates Neon for Void's team.
    //
    //   CONTRACT 2 (REMNANTS — WHICH SIDE AM I ON):
    //   The most ambiguous ultimate. Void deals damage to ALL nearby units —
    //   enemy and ally. Then shields ALL nearby units — enemy and ally.
    //   The message: he doesn't know which side he's on.
    //   Or he knows exactly which side, and it's neither.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWhichSideServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.whichSideMPCost : 130f;
        if (rTimer > 0 || currentMP.Value < mpCost || ultimateActive.Value) return;
        rTimer = data != null ? data.whichSideCooldown : 130f;
        currentMP.Value -= mpCost;
        ultimateActive.Value = true;
        if (inStealth.Value) ExitStealth();
        WhichSideActivateClientRpc(activeContract.Value);
        switch (activeContract.Value)
        {
            case 0: StartCoroutine(WhichSide_Extraction(target)); break;
            case 1: StartCoroutine(WhichSide_VanishingAct(target)); break;
            case 2: StartCoroutine(WhichSide_WhichSide()); break;
        }
    }
    IEnumerator WhichSide_Extraction(Vector3 target)
    {
        float execThreshold = data != null ? data.archExecThreshold : 0.4f;
        float execDmg       = data != null ? data.archExecDamage    : 360f;
        float normalDmg     = data != null ? data.archNormalDamage  : 220f;
        var hits = Physics.OverlapSphere(target, 2f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            bool canExecute = e.currentHP.Value < e.maxHP.Value * execThreshold;
            if (canExecute)
            {
                // Execute
                e.TakeDamageServerRpc(D(execDmg));
            }
            else
            {
                // Massive damage + teleport behind
                e.TakeDamageServerRpc(D(normalDmg));
                Vector3 behind = e.transform.position -
                    (e.transform.forward * 1.5f);
                var cc = GetComponent<CharacterController>();
                if (cc != null) { cc.enabled = false; transform.position = behind; cc.enabled = true; }
            }
            break;
        }
        ultimateActive.Value = false;
        yield return null;
    }
    IEnumerator WhichSide_VanishingAct(Vector3 target)
    {
        float dur = data != null ? data.syndVanishDur : 5f;
        float dmg = data != null ? data.syndVanishDmg : 200f;
        float rad = data != null ? data.syndVanishRadius : 7f;
        EnterStealth(dur);
        yield return new WaitForSeconds(dur);
        // Reappear at target
        var cc = GetComponent<CharacterController>();
        if (cc != null) { cc.enabled = false; transform.position = target; cc.enabled = true; }
        ExitStealth();
        // AOE on reappear
        var hits = Physics.OverlapSphere(target, rad);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(dmg));
        }
        ultimateActive.Value = false;
        VanishingActReappearClientRpc(target);
    }
    [ClientRpc]
    void VanishingActReappearClientRpc(Vector3 pos)
    {
        GetComponent<Animator>()?.SetTrigger("VanishingActReappear");
    }
    IEnumerator WhichSide_WhichSide()
    {
        float dmg    = data != null ? data.remnWhichDmg    : 180f;
        float shield = data != null ? data.remnWhichShield : 0.25f;
        float radius = data != null ? data.remnWhichRadius : 6f;
        var hits = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in hits)
        {
            var u = c.GetComponent<BaseHero>();
            if (u == null || u == this) continue;
            // Damage everyone
            u.TakeDamageServerRpc(D(dmg));
            // Shield everyone — enemy and ally
            u.buffManager?.AddBuff("Void_WhichSide_Shield",
                BuffType.ArmorBonus, shield, 4f);
        }
        ultimateActive.Value = false;
        yield return null;
    }
    [ClientRpc]
    void WhichSideActivateClientRpc(int contract)
    {
        string[] triggers = { "WhichSide_Arch", "WhichSide_Synd", "WhichSide_Remn" };
        GetComponent<Animator>()?.SetTrigger(triggers[contract]);
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    IEnumerator Dash(Vector3 target, float dur, float spd)
    {
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        while (elapsed < dur)
        {
            cc?.Move(dir * spd * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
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
    public float  GetQCooldownPercent()   => qTimer > 0 ? qTimer / (data != null ? data.voidStepCooldown  : 10f)  
: 0f;
    public float  GetWCooldownPercent()   => wTimer > 0 ? wTimer / (data != null ? data.markCooldown      : 18f)  
: 0f;
    public float  GetECooldownPercent()   => eTimer > 0 ? eTimer / (data != null ? data.approachCooldown  : 14f)  
: 0f;
    public float  GetRCooldownPercent()   => rTimer > 0 ? rTimer / (data != null ? data.whichSideCooldown : 130f) 
: 0f;
    public bool   IsInStealth()           => inStealth.Value;
    public bool   IsUltimateActive()      => ultimateActive.Value;
    public int    GetActiveContract()     => activeContract.Value;
    public bool   IsContractSwitchUsed() => contractSwitchUsed.Value;
    public ulong  GetMarkedTarget()       => markedTarget.Value;
}
