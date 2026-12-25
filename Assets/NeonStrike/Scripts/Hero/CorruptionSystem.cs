// Assets/Scripts/Hero/CorruptionSystem.cs
// We Who Remain — STRIKE Corruption Stage System
// Implements all five corruption stages, Corruption Debt, and The Break
// per the We Who Remain Systems Design Document v1.0

using UnityEngine;
using UnityEngine.Events;
using Unity.Netcode;
using System.Collections;

// ─────────────────────────────────────────────────────────────────────────────
//  ENUMS & DATA STRUCTS
// ─────────────────────────────────────────────────────────────────────────────

public enum CorruptionStage
{
    Clean           = 0,
    TheGift         = 1,
    TheHunger       = 2,
    TheUnmaking     = 3,
    TheArchitecture = 4,
    Cathedral       = 5
}

[System.Serializable]
public class CorruptionStageData
{
    public CorruptionStage stage;
    public string stageName;
    public float corruptionPointsRequired;

    [Header("Stat Modifiers")]
    public float bonusMaxHP;
    public float bonusMaxMP;
    public float bonusMoveSpeed;
    public float bonusDamageMultiplier;   // 0.1 = +10%
    public float bonusAbilityPower;
    public float damageReductionBonus;    // 0.05 = +5%

    [Header("Channel")]
    public bool  immuneToChannel;
    public float channelMoveSpeedPenalty; // only used if !immuneToChannel

    [Header("Flags")]
    public bool canTriggerBreak;
    public bool leavesBurnMarks;
}

// ─────────────────────────────────────────────────────────────────────────────
//  CORRUPTION SYSTEM
// ─────────────────────────────────────────────────────────────────────────────

[RequireComponent(typeof(BaseHero))]
public class CorruptionSystem : NetworkBehaviour
{
    // ── Networked Variables ──────────────────────────────────────────────────

    public NetworkVariable<int> currentStageIndex = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> corruptionPoints = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> corruptionDebt = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isInBreak = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isInChannel = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Stage Configuration ──────────────────────────────────────────────────

    [Header("Corruption Stages")]
    public CorruptionStageData[] stages = new CorruptionStageData[]
    {
        new CorruptionStageData {
            stage = CorruptionStage.Clean,      stageName = "Clean",
            corruptionPointsRequired = 0f,
            bonusMaxHP = 0,   bonusMaxMP = 0,   bonusMoveSpeed = 0,
            bonusDamageMultiplier = 0,          bonusAbilityPower = 0,
            damageReductionBonus = 0,           immuneToChannel = false,
            channelMoveSpeedPenalty = 0.20f,    canTriggerBreak = false,
            leavesBurnMarks = false
        },
        new CorruptionStageData {
            stage = CorruptionStage.TheGift,    stageName = "The Gift",
            corruptionPointsRequired = 100f,
            bonusMaxHP = 50,  bonusMaxMP = 20,  bonusMoveSpeed = 0.5f,
            bonusDamageMultiplier = 0.05f,      bonusAbilityPower = 5f,
            damageReductionBonus = 0.05f,       immuneToChannel = true,
            channelMoveSpeedPenalty = 0f,       canTriggerBreak = false,
            leavesBurnMarks = false
        },
        new CorruptionStageData {
            stage = CorruptionStage.TheHunger,  stageName = "The Hunger",
            corruptionPointsRequired = 250f,
            bonusMaxHP = 100, bonusMaxMP = 40,  bonusMoveSpeed = 1.2f,
            bonusDamageMultiplier = 0.12f,      bonusAbilityPower = 15f,
            damageReductionBonus = 0.08f,       immuneToChannel = true,
            channelMoveSpeedPenalty = 0f,       canTriggerBreak = false,
            leavesBurnMarks = false
        },
        new CorruptionStageData {
            stage = CorruptionStage.TheUnmaking, stageName = "The Unmaking",
            corruptionPointsRequired = 500f,
            bonusMaxHP = 175, bonusMaxMP = 60,  bonusMoveSpeed = 1.8f,
            bonusDamageMultiplier = 0.22f,      bonusAbilityPower = 30f,
            damageReductionBonus = 0.12f,       immuneToChannel = true,
            channelMoveSpeedPenalty = 0f,       canTriggerBreak = true,
            leavesBurnMarks = false
        },
        new CorruptionStageData {
            stage = CorruptionStage.TheArchitecture, stageName = "The Architecture",
            corruptionPointsRequired = 850f,
            bonusMaxHP = 300, bonusMaxMP = 80,  bonusMoveSpeed = 2.5f,
            bonusDamageMultiplier = 0.38f,      bonusAbilityPower = 55f,
            damageReductionBonus = 0.18f,       immuneToChannel = true,
            channelMoveSpeedPenalty = 0f,       canTriggerBreak = true,
            leavesBurnMarks = true
        },
        new CorruptionStageData {
            stage = CorruptionStage.Cathedral,  stageName = "Cathedral",
            corruptionPointsRequired = 1500f,
            bonusMaxHP = 500, bonusMaxMP = 120, bonusMoveSpeed = 3.5f,
            bonusDamageMultiplier = 0.60f,      bonusAbilityPower = 90f,
            damageReductionBonus = 0.25f,       immuneToChannel = true,
            channelMoveSpeedPenalty = 0f,       canTriggerBreak = true,
            leavesBurnMarks = true
        }
    };

    // ── Corruption Debt & The Break ──────────────────────────────────────────

    [Header("Corruption Debt / The Break")]
    public float breakThreshold               = 100f;
    public float breakDamageMultiplier        = 2.5f;
    public float breakDuration                = 6f;
    public float postBreakVulnerabilityMult   = 1.6f;
    public float postBreakWeaknessDuration    = 12f;

    // ── The Channel ──────────────────────────────────────────────────────────

    [Header("The Channel")]
    public float channelDamagePerSecond       = 30f;
    [HideInInspector] public bool channelSurging = false; // set by GameManager
    public float channelSurgeMultiplier       = 2f;

    // ── Events ───────────────────────────────────────────────────────────────

    [Header("Events")]
    public UnityEvent<CorruptionStage> OnStageAdvanced;
    public UnityEvent                  OnBreakStarted;
    public UnityEvent                  OnBreakEnded;
    public UnityEvent<float>           OnDebtChanged;

    // ── Private ──────────────────────────────────────────────────────────────

    private BaseHero hero;
    private float    channelTimer;
    private bool     isPostBreakWeak;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        hero = GetComponent<BaseHero>();
        currentStageIndex.OnValueChanged += HandleStageChanged;
        corruptionDebt.OnValueChanged    += HandleDebtChanged;
        isInBreak.OnValueChanged         += HandleBreakChanged;
    }

    public override void OnNetworkDespawn()
    {
        currentStageIndex.OnValueChanged -= HandleStageChanged;
        corruptionDebt.OnValueChanged    -= HandleDebtChanged;
        isInBreak.OnValueChanged         -= HandleBreakChanged;
    }

    void Update()
    {
        if (!IsServer) return;
        HandleChannelDamage();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Award corruption points — kills, objectives, node captures.</summary>
    public void AddCorruptionPoints(float amount)
    {
        if (!IsServer) return;
        corruptionPoints.Value += amount;
        CheckStageAdvancement();
    }

    [ServerRpc] public void AddCorruptionPointsServerRpc(float amount) => AddCorruptionPoints(amount);

    /// <summary>Add Corruption Debt — buying powerful items / Corruption Upgrades.</summary>
    public void AddCorruptionDebt(float amount)
    {
        if (!IsServer) return;
        corruptionDebt.Value = Mathf.Clamp(corruptionDebt.Value + amount, 0f, breakThreshold * 1.5f);
        if (corruptionDebt.Value >= breakThreshold && !isInBreak.Value && !isPostBreakWeak)
            TriggerBreak();
    }

    [ServerRpc] public void AddCorruptionDebtServerRpc(float amount) => AddCorruptionDebt(amount);

    /// <summary>Reduce Corruption Debt — objectives, Angels support, takedowns.</summary>
    public void ReduceCorruptionDebt(float amount)
    {
        if (!IsServer) return;
        corruptionDebt.Value = Mathf.Max(0f, corruptionDebt.Value - amount);
    }

    [ServerRpc] public void ReduceCorruptionDebtServerRpc(float amount) => ReduceCorruptionDebt(amount);

    /// <summary>Alias used by hero scripts: current stage as 0..5.</summary>
    public NetworkVariable<int> currentStage => currentStageIndex;

    public CorruptionStageData GetCurrentStageData()
    {
        int idx = Mathf.Clamp(currentStageIndex.Value, 0, stages.Length - 1);
        return stages[idx];
    }

    public CorruptionStage GetCurrentStage() => GetCurrentStageData().stage;

    public void EnterChannel()  { if (IsServer) isInChannel.Value = true; }
    public void ExitChannel()   { if (IsServer) isInChannel.Value = false; }

    /// <summary>
    /// Returns the outgoing damage multiplier for this hero.
    /// Includes Break bonus and stage bonus. Apply to damage before dealing it.
    /// </summary>
    public float GetDamageMultiplier()
    {
        float mult = 1f + GetCurrentStageData().bonusDamageMultiplier;
        if (isInBreak.Value)         mult *= breakDamageMultiplier;
        if (isPostBreakWeak)         mult *= 0.6f;
        return mult;
    }

    /// <summary>
    /// Returns incoming damage multiplier. Used by TakeDamage logic.
    /// High debt = more vulnerable. Post-break = very vulnerable.
    /// </summary>
    public float GetIncomingDamageMultiplier()
    {
        float mult = 1f;
        float debtRatio = corruptionDebt.Value / breakThreshold;
        mult += debtRatio * 0.3f;      // up to +30% incoming damage at max debt
        if (isPostBreakWeak) mult *= postBreakVulnerabilityMult;
        return mult;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  INTERNAL
    // ─────────────────────────────────────────────────────────────────────────

    private void CheckStageAdvancement()
    {
        if (!IsServer) return;
        if (currentStageIndex.Value >= stages.Length - 1) return;

        int nextIdx = currentStageIndex.Value + 1;
        if (corruptionPoints.Value >= stages[nextIdx].corruptionPointsRequired)
        {
            currentStageIndex.Value = nextIdx;
            ApplyStageStatChanges(stages[nextIdx]);
        }
    }

    private void ApplyStageStatChanges(CorruptionStageData data)
    {
        if (hero == null) return;
        hero.maxHP.Value      += data.bonusMaxHP;
        hero.currentHP.Value  = Mathf.Min(hero.currentHP.Value + data.bonusMaxHP, hero.maxHP.Value);
        hero.maxMP.Value      += data.bonusMaxMP;
        hero.moveSpeed        += data.bonusMoveSpeed;
    }

    private void TriggerBreak()
    {
        if (!IsServer) return;
        isInBreak.Value = true;
        StartCoroutine(BreakRoutine());
    }

    private IEnumerator BreakRoutine()
    {
        // Power spike
        yield return new WaitForSeconds(breakDuration);

        isInBreak.Value  = false;
        isPostBreakWeak  = true;
        corruptionDebt.Value = 0f;

        // Weakness phase
        yield return new WaitForSeconds(postBreakWeaknessDuration);
        isPostBreakWeak = false;
    }

    private void HandleChannelDamage()
    {
        if (!isInChannel.Value) return;

        CorruptionStageData data = GetCurrentStageData();
        if (data.immuneToChannel) return;

        channelTimer += Time.deltaTime;
        if (channelTimer >= 1f)
        {
            channelTimer = 0f;
            float dmg = channelDamagePerSecond;
            if (channelSurging) dmg *= channelSurgeMultiplier;
            hero.ApplyDamage(dmg);
        }
    }

    // ── NetworkVariable Callbacks ────────────────────────────────────────────

    private void HandleStageChanged(int prev, int next)
    {
        CorruptionStage newStage = stages[Mathf.Clamp(next, 0, stages.Length - 1)].stage;
        OnStageAdvanced?.Invoke(newStage);
        Debug.Log($"{gameObject.name} advanced to corruption stage: {newStage}");
    }

    private void HandleDebtChanged(float prev, float next) => OnDebtChanged?.Invoke(next);

    private void HandleBreakChanged(bool prev, bool next)
    {
        if (next) OnBreakStarted?.Invoke();
        else      OnBreakEnded?.Invoke();
    }
}
