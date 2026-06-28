// Assets/Scripts/Heroes/Corrupted/SirenHero.cs
// Neon Strike — SIREN | Controller / Mage
// Faction: THE CATHEDRAL WATCH (loosely) | Corruption: Stage 4 (Fluid lower body)
// "Her daughter is Mercy's patient; she protects the clinic from other Stage 4s."
//
// She sings so you stay.
// That's what Stage 4 does — her voice developed a second resonant layer
// she never asked for. The first layer is still hers.
// The second layer is something else entirely.
// Her lower body is fluid now. Bioluminescent. Shifting.
// She didn't choose Stage 4. She chose to stay near the clinic.
// Those aren't the same choice.
// Her daughter is inside.
// She is outside.
// That's the whole story.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class SirenHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public SirenAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// RESONANCE stacks (0-6).
    /// Built while singing (Q active) and from enemies pulled (E).
    /// Every ability effect scales with current resonance.
    /// Visible to all players — enemies need to know when she's at full song.
    /// </summary>
    public NetworkVariable<int> resonance = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Siren is currently singing (Q toggled on).
    /// While true: resonance builds, passive pull active, move speed reduced.
    /// </summary>
    public NetworkVariable<bool> singing = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether SHE'S STILL THERE (R) is channeling.
    /// Cannot move during channel. Cannot be interrupted.
    /// </summary>
    public NetworkVariable<bool> channeling = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float resonanceBuildTimer;
    private float passivePullTimer;
    // Tracks whether a Sunday or Mercy is nearby (clinic synergy passive)
    private bool clinicAllyNearby;
    private float clinicCheckTimer;
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 1100f;
        float mp = data != null ? data.baseMP : 490f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 4.8f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateSingPassive();
        UpdateClinicSynergy();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — SHE SANG FIRST
    //
    // Siren's Stage 4 corruption gave her voice a second layer.
    // The first layer is still hers. She earned it.
    // The second layer draws things toward her whether she wants it to or not.
    //
    // PART 1 — PASSIVE RESONANCE PULL:
    // While SINGING (Q active): enemies within 6 units are continuously
    // drawn slightly toward Siren. Not a full pull — a gentle, constant drift.
    // The longer they stay in range, the more disorienting it becomes.
    // The pull intensifies with resonance stacks.
    //
    // PART 2 — CHANNEL IMMUNITY:
    // Siren is Stage 4. The Channel (liquid STRIKE) doesn't hurt her.
    // She moves through it at full speed with no damage.
    // The STRIKE feeds her resonance instead — she gains +1 resonance
    // every 3 seconds while standing in The Channel.
    // She walks through things that would kill others.
    // She stayed near the clinic. Some things are worth it.
    //
    // PART 3 — CLINIC SYNERGY:
    // If SUNDAY or MERCY is within 10 units of Siren, her healing output
    // from R increases by 25%. They work on the same patients from
    // different sides of a door. This is as close as they can get.
    // Neither of them mentions it.
    //
    // PART 4 — RESONANT SECOND LAYER (Visual):
    // Sound waves are visible around Siren at all times — faint, always present.
    // While singing they intensify. At max resonance they are unavoidable.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateSingPassive()
    {
        if (!singing.Value) return;
        // Passive pull while singing
        passivePullTimer += Time.deltaTime;
        float pullInterval = data != null ? data.passivePullInterval : 0.5f;
        if (passivePullTimer >= pullInterval)
        {
            passivePullTimer = 0f;
            ApplyPassivePull();
        }
        // Build resonance over time while singing
        resonanceBuildTimer += Time.deltaTime;
        float buildTime = data != null ? data.resonanceBuildTime : 1.5f;
        int   maxRes    = data != null ? data.maxResonance       : 6;
        if (resonanceBuildTimer >= buildTime && resonance.Value < maxRes)
        {
            resonance.Value++;
            resonanceBuildTimer = 0f;
            ResonanceBuildClientRpc(resonance.Value);
        }
    }
    void ApplyPassivePull()
    {
        float radius   = data != null ? data.passivePullRadius : 6f;
        float pullDist = data != null ? data.passivePullStrength : 0.3f;
        // Pull intensifies with stacks
        float scaledPull = pullDist * (1f + resonance.Value * 0.1f);
        var nearby = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in nearby)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            Vector3 dir = (transform.position - e.transform.position).normalized;
            e.GetComponent<CharacterController>()?.Move(dir * scaledPull);
        }
    }
    void UpdateClinicSynergy()
    {
        clinicCheckTimer += Time.deltaTime;
        if (clinicCheckTimer < 2f) return;
        clinicCheckTimer = 0f;
        float radius = data != null ? data.clinicSynergyRadius : 10f;
        clinicAllyNearby = false;
        var nearby = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in nearby)
        {
            var hero = c.GetComponent<BaseHero>();
            if (hero == null || hero.OwnerClientId != OwnerClientId) continue;
            if (hero is SundayHero || hero is MercyHero)
            {
                clinicAllyNearby = true;
                ClinicSynergyClientRpc(true);
                break;
            }
        }
    }
    [ClientRpc]
    void ClinicSynergyClientRpc(bool active)
    {
        // Subtle visual warmth — the connection between them
        // No announcement. Just a faint warm glow.
        GetComponent<Animator>()?.SetTrigger(active ? "ClinicSynergy" : "ClinicSynergyEnd");
    }
    [ClientRpc]
    void ResonanceBuildClientRpc(int currentLevel)
    {
        // Intensify sound wave VFX around Siren
        // At max: unavoidable — fills the screen edges
        GetComponent<Animator>()?.SetInteger("ResonanceLevel", currentLevel);
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: ToggleSingServerRpc();           break;
            case 1: CastTheVoiceServerRpc(targetPos); break;
            case 2: CastPullThemServerRpc(targetPos); break;
            case 3: CastShesStillThereServerRpc();   break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — SING / RELEASE (Toggle)
    //
    // SING (toggle on):
    //   Siren begins singing. Move speed reduced by 20% while singing.
    //   Resonance builds over time (1 stack per 1.5s, max 6).
    //   Passive pull activates immediately.
    //   The sound wave VFX intensifies with each stack.
    //
    // RELEASE (toggle off):
    //   Siren releases all accumulated resonance in a burst.
    //   Damage and effects scale with stacks consumed:
    //   1-2 stacks: modest damage + slow
    //   3-4 stacks: strong damage + stun
    //   5-6 stacks: massive damage + stun + pulls all enemies inward
    //
    //   All resonance is consumed on release.
    //   Cooldown begins on release, not on activation.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void ToggleSingServerRpc()
    {
        if (singing.Value)
        {
            // RELEASE
            float mpCost = data != null ? data.singReleaseMPCost : 0f;
            currentMP.Value = Mathf.Max(0f, currentMP.Value - mpCost);
            qTimer = data != null ? data.singCooldown : 6f;
            StartCoroutine(ReleaseSong());
            singing.Value = false;
            // Restore move speed
            buffManager?.RemoveBuff("Sing_SpeedReduction");
            SingToggleClientRpc(false, resonance.Value);
        }
        else
        {
            // START SINGING
            if (qTimer > 0) return;
            singing.Value = true;
            resonanceBuildTimer = 0f;
            // Move speed penalty while singing
            float penalty = data != null ? data.singingSpeedPenalty : 0.2f;
            buffManager?.AddBuff("Sing_SpeedReduction",
                BuffType.MoveSpeedBonus, -penalty, 999f);
            SingToggleClientRpc(true, 0);
        }
    }
    IEnumerator ReleaseSong()
    {
        int   stacks   = resonance.Value;
        float baseDmg  = data != null ? data.singReleaseDamage : 40f;
        float radius   = data != null ? data.singReleaseRadius : 6f;
        float dmgMult  = 1f + (stacks * (data != null ? data.singReleaseStackMult : 0.3f));
        float finalDmg = baseDmg * dmgMult;
        var hits = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(finalDmg));
            if (stacks >= 5) // Max tier — pull + stun
            {
                Vector3 dir = (transform.position - e.transform.position).normalized;
                e.GetComponent<CharacterController>()?.Move(dir * 3f);
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun,
                    data != null ? data.singMaxStunDur : 1.5f,
                    0f, OwnerClientId);
            }
            else if (stacks >= 3) // Mid tier — stun
            {
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun,
                    data != null ? data.singMidStunDur : 0.8f,
                    0f, OwnerClientId);
            }
            else // Low tier — slow
            {
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 2f, 0.4f, OwnerClientId);
            }
        }
        // Consume all resonance
        resonance.Value = 0;
        yield return null;
    }
    [ClientRpc]
    void SingToggleClientRpc(bool startingSing, int stacksOnRelease)
    {
        if (startingSing)
            GetComponent<Animator>()?.SetTrigger("SingStart");
        else
            GetComponent<Animator>()?.SetTrigger(
                stacksOnRelease >= 5 ? "SingReleaseMax" :
                stacksOnRelease >= 3 ? "SingReleaseMid" :
                "SingReleaseLow");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — THE VOICE
    // Single target. The full weight of Stage 4 resonance directed at one person.
    //
    // Below 3 resonance stacks:
    //   Damages + silences. The voice is beautiful and wrong.
    //   Enemies can hear but not speak.
    //
    // At 3-4 resonance stacks:
    //   Damages + stuns. The voice is overwhelming.
    //   The second resonant layer is fully audible now.
    //
    // At 5-6 resonance stacks:
    //   Damages + stuns + the enemy is pulled step by step toward Siren
    //   over the stun duration. They can't stop moving toward her.
    //   She doesn't want them here. The sound doesn't ask.
    //
    // If target is already SLOWED (from passive pull or E):
    //   All effects enhanced — she already had them.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastTheVoiceServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.voiceMPCost : 60f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        wTimer = data != null ? data.voiceCooldown : 14f;
        currentMP.Value -= mpCost;
        var hits = Physics.OverlapSphere(target, data != null ? data.voiceRadius : 9f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            float dmg = data != null ? data.voiceDamage : 95f;
            float resMult = 1f + (resonance.Value * (data != null ? data.voiceResScale : 0.08f));
            bool alreadySlowed = e.buffManager?.HasBuff("Siren_Pull") ?? false;
            float enhMult = alreadySlowed ? 1.2f : 1f;
            e.TakeDamageServerRpc(D(dmg * resMult * enhMult));
            if (resonance.Value >= 5) // Max tier — stun + inward pull
            {
                float stunDur = data != null ? data.voiceMaxStunDur : 1f;
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, stunDur, 0f, OwnerClientId);
                StartCoroutine(PullDuringStun(e, stunDur));
            }
            else if (resonance.Value >= 3) // Mid tier — stun
            {
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun,
                    data != null ? data.voiceMidStunDur : 0.8f * enhMult,
                    0f, OwnerClientId);
            }
            else // Low tier — silence
            {
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Silence,
                    data != null ? data.voiceSilenceDur : 2f * enhMult,
                    0f, OwnerClientId);
            }
            // Add to resonance from successful voice hit
            if (resonance.Value < (data != null ? data.maxResonance : 6))
                resonance.Value++;
            return; // Single target
        }
    }
    IEnumerator PullDuringStun(BaseHero target, float stunDur)
    {
        float elapsed = 0f;
        while (elapsed < stunDur)
        {
            if (target == null) yield break;
            Vector3 dir = (transform.position - target.transform.position).normalized;
            target.GetComponent<CharacterController>()?.Move(dir * 1.5f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — PULL THEM
    // Wide AoE pull. Every enemy in range is dragged toward Siren.
    // She doesn't want them here. Her voice doesn't ask permission.
    //
    // Each enemy successfully pulled: +1 resonance stack.
    // Enemies who enter The Channel from this pull take STRIKE damage
    //   (unless they are Stage 1+ corruption — then they're fine).
    //
    // Applies a brief slow after the pull lands —
    //   they're disoriented by being somewhere they didn't choose.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastPullThemServerRpc(Vector3 center)
    {
        float mpCost = data != null ? data.pullMPCost : 65f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.pullCooldown : 20f;
        currentMP.Value -= mpCost;
        float radius  = data != null ? data.pullRadius   : 7f;
        float pullDist = data != null ? data.pullDistance : 2f;
        float dmg      = data != null ? data.pullDamage   : 75f;
        int   maxRes   = data != null ? data.maxResonance : 6;
        var hits = Physics.OverlapSphere(center, radius);
        int pulled = 0;
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(dmg));
            Vector3 dir = (transform.position - e.transform.position).normalized;
            e.GetComponent<CharacterController>()?.Move(dir * pullDist);
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Slow, 1.5f, 0.4f, OwnerClientId);
            e.buffManager?.AddBuff("Siren_Pull", BuffType.MoveSpeedBonus, 0f, 2f);
            pulled++;
        }
        // Build resonance from pull
        int resGain = Mathf.Min(pulled, maxRes - resonance.Value);
        resonance.Value += resGain;
        PullThemClientRpc(pulled);
    }
    [ClientRpc]
    void PullThemClientRpc(int enemiesPulled)
    {
        GetComponent<Animator>()?.SetTrigger(
            enemiesPulled >= 3 ? "PullMax" : "Pull");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — SHE'S STILL THERE
    // Siren plants herself and channels for 5 seconds.
    // She cannot move during the channel. She chose this ground.
    //
    // While channeling:
    //   Allies within 10 units: healed per second (she protects the clinic)
    //   Enemies within 10 units: damaged per second (Stage 4 resonance)
    //   At max resonance: both effects are doubled
    //
    // On channel end — FINAL RESONANCE PULSE:
    //   All remaining resonance stacks detonate outward.
    //   Damage per stack. Stun per 2 stacks.
    //   All resonance consumed.
    //
    // If SUNDAY or MERCY is within range: healing output +25%.
    //   They're working the same shift from different rooms.
    //   Her daughter is somewhere in there.
    //   She's still there.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastShesStillThereServerRpc()
    {
        float mpCost = data != null ? data.channelMPCost : 130f;
        if (rTimer > 0 || currentMP.Value < mpCost || channeling.Value) return;
        rTimer = data != null ? data.channelCooldown : 140f;
        currentMP.Value -= mpCost;
        // Cannot channel while singing
        if (singing.Value)
        {
            singing.Value = false;
            buffManager?.RemoveBuff("Sing_SpeedReduction");
        }
        StartCoroutine(ShesStillThere());
    }
    IEnumerator ShesStillThere()
    {
        channeling.Value = true;
        float duration  = data != null ? data.channelDuration   : 5f;
        float radius    = data != null ? data.channelRadius      : 10f;
        float allyHPS   = data != null ? data.channelAllyHPS     : 55f;
        float enemyDPS  = data != null ? data.channelEnemyDPS    : 55f;
        float healMult  = buffManager?.GetHealingMultiplier() ?? 1f;
        float elapsed   = 0f;
        // Root Siren in place
        GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Root, duration, 0f, OwnerClientId);
        ShesStillThereActivateClientRpc();
        while (elapsed < duration)
        {
            bool maxRes     = resonance.Value >= (data != null ? data.maxResonance : 6);
            float resMult   = maxRes ? 2f : 1f;
            float clinicMult = clinicAllyNearby
                ? (data != null ? data.clinicSynergyHealBonus : 1.25f)
                : 1f;
            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var c in hits)
            {
                var u = c.GetComponent<BaseHero>();
                if (u == null || u == this) continue;
                if (u.OwnerClientId == OwnerClientId)
                {
                    u.Heal(allyHPS * resMult * healMult * clinicMult * Time.deltaTime);
                }
                else
                {
                    u.TakeDamageServerRpc(D(enemyDPS * resMult) * Time.deltaTime);
                    u.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, 0.2f, 0.3f, OwnerClientId);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Final resonance pulse
        FinalPulse();
        channeling.Value = false;
        ShesStillThereEndClientRpc();
    }
    void FinalPulse()
    {
        int   stacks    = resonance.Value;
        float pulseDmg  = data != null ? data.finalPulseDamagePerStack : 45f;
        float radius    = data != null ? data.channelRadius            : 10f;
        bool  stun      = stacks >= 2;
        var hits = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(pulseDmg * stacks));
            if (stun)
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun,
                    0.3f * Mathf.Floor(stacks / 2f),
                    0f, OwnerClientId);
        }
        resonance.Value = 0;
        FinalPulseClientRpc(stacks);
    }
    [ClientRpc]
    void ShesStillThereActivateClientRpc()
    {
        // Channel VFX — bioluminescent lower body intensifies
        // Sound waves fill the area
        GetComponent<Animator>()?.SetTrigger("ShesStillThere");
    }
    [ClientRpc]
    void ShesStillThereEndClientRpc()
    {
        GetComponent<Animator>()?.SetTrigger("ShesStillThereEnd");
    }
    [ClientRpc]
    void FinalPulseClientRpc(int stacks)
    {
        // Pulse intensity scales with stacks — max stacks creates screen shake
        GetComponent<Animator>()?.SetInteger("FinalPulseStacks", stacks);
        GetComponent<Animator>()?.SetTrigger("FinalPulse");
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    float D(float baseDmg) => baseDmg * (buffManager?.GetDamageMultiplier() ?? 1f);
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public float GetQCooldownPercent()  => qTimer > 0 ? qTimer / (data != null ? data.singCooldown    : 6f)   : 
0f;
    public float GetWCooldownPercent()  => wTimer > 0 ? wTimer / (data != null ? data.voiceCooldown   : 14f)  : 
0f;
    public float GetECooldownPercent()  => eTimer > 0 ? eTimer / (data != null ? data.pullCooldown    : 20f)  : 
0f;
    public float GetRCooldownPercent()  => rTimer > 0 ? rTimer / (data != null ? data.channelCooldown : 140f) : 
0f;
    public bool  IsSinging()            => singing.Value;
    public bool  IsChanneling()         => channeling.Value;
    public int   GetResonance()         => resonance.Value;
    public bool  HasClinicSynergy()     => clinicAllyNearby;
}
