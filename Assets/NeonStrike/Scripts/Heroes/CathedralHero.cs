// Assets/Scripts/Heroes/Corrupted/CathedralHero.cs
// We Who Remain — CATHEDRAL | Juggernaut / Boss Tier
// Faction: THE CATHEDRAL | Corruption: Stage 5 (Architectural silhouette)
// "The only Stage 5 with remaining communication ability.
// Occasionally leaves child's drawings."
//
// THIS IS WHAT FULL REALIZATION LOOKS LIKE.
//
// Design Notes:
// Cathedral is not a normal hero. They are a Stage 5 entity — the
// apex of STRIKE corruption. 5000 HP. Slow. Immovable in presence.
// Every system bends around them. They are the map objective made playable.
//
// Their E ability — SOMETHING TRYING — is the most important ability
// in the game. It heals an ally. That's all it does.
// The fact that Cathedral still does this is everything.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class CathedralHero : BaseHero
{
// ─── Inspector Reference ────────────────────────────────────────────────
[Header("Ability Data (ScriptableObject)")]
public CathedralAbilityData data;
// ─── Networked State ────────────────────────────────────────────────────
/// <summary>
/// SIGNAL RESONANCE (0-10). Builds as Cathedral stays in combat.
/// At max resonance: Q pulls further, W stuns longer, R becomes available.
/// Visible to all — enemies need to know when Cathedral is at full power.
/// </summary>
public NetworkVariable<int> signalResonance = new NetworkVariable<int>(
0,
NetworkVariableReadPermission.Everyone,
NetworkVariableWritePermission.Server);
/// <summary>
/// Whether FULL CATHEDRAL has been used this match.
/// Once per game. Cannot be reset.
/// </summary>
public NetworkVariable<bool> fullCathedralUsed = new NetworkVariable<bool>(
false,
NetworkVariableReadPermission.Everyone,
NetworkVariableWritePermission.Server);
/// <summary>
/// Whether FULL CATHEDRAL surge is currently active.
/// </summary>
public NetworkVariable<bool> surgeActive = new NetworkVariable<bool>(
false,
NetworkVariableReadPermission.Everyone,
NetworkVariableWritePermission.Server);

/// <summary>
/// Number of drawings left this match (max 3 — one per kill).
/// Tracked for the collectible cosmetic system.
/// </summary>
public NetworkVariable<int> drawingsLeft = new NetworkVariable<int>(
3,
NetworkVariableReadPermission.Everyone,
NetworkVariableWritePermission.Server);
// ─── Private State ───────────────────────────────────────────────────────
private float qTimer, wTimer, eTimer, rTimer;
private float resonanceTimer;
private float electricalPulseTimer;
// ─── Setup ───────────────────────────────────────────────────────────────
public override void OnNetworkSpawn()
{
base.OnNetworkSpawn();
if (!IsServer) return;
float hp = data != null ? data.baseHP : 5000f;
float mp = data != null ? data.baseMP : 1000f;
maxHP.Value = hp;
currentHP.Value = hp;
maxMP.Value = mp;
currentMP.Value = mp;
moveSpeed = data != null ? data.baseMoveSpeed : 4.0f;
// Stage 5 permanent armor — Cathedral absorbs damage at a fundamental level
float dr = data != null ? data.permanentDamageReduction : 0.4f;
buffManager?.AddPermanentBuff("FullRealization_DR", BuffType.ArmorBonus, dr);
}
// ─── Update ──────────────────────────────────────────────────────────────
void Update()
{
if (!IsServer) return;
TickCooldowns();
UpdateArchitecturalPresence();
UpdateSignalResonance();
UpdateElectricalInterference();
}
// ─────────────────────────────────────────────────────────────────────────
// PASSIVE — ARCHITECTURAL PRESENCE
//
// Cathedral's Stage 5 existence warps everything nearby.
//
// 1. GRAVITY FIELD: Enemies within 6 units are continuously slowed.
// The slow intensifies the longer they remain in range.
//
// 2. SCORCHED GROUND: Cathedral leaves scorched marks on terrain.
// Enemies who step on scorched ground take minor damage.
// (Visual only for now — full terrain system hooks in later.)
//
// 3. NEUTRAL CATHEDRAL RECOGNITION: Cathedral entities on the map
// (The Cathedral Signal objective, Cathedral Migration entities)
// do NOT attack the playable Cathedral. They recognize the signal.

// This is handled in the objective system — Cathedral is flagged
// as immune to neutral Cathedral damage.
//
// 4. CHILD'S DRAWING: On each kill (max 3 per match), Cathedral
// drops a child's drawing at the kill location.
// This is a collectible cosmetic — players can interact with it.
// Each drawing is a fragment of a larger picture.
// The community will piece together what it shows.
// ─────────────────────────────────────────────────────────────────────────
void UpdateArchitecturalPresence()
{
float slowRadius = data != null ? data.presenceSlowRadius : 6f;
float slowAmt = data != null ? data.presenceSlowAmount : 0.15f;
var nearby = Physics.OverlapSphere(transform.position, slowRadius);
foreach (var c in nearby)
{
var e = c.GetComponent<BaseHero>();
if (e == null || !IsEnemy(e)) continue;
e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
StatusEffectType.Slow, 0.2f, slowAmt, OwnerClientId);
}
}
void UpdateSignalResonance()
{
// Build resonance in combat (enemies nearby)
int maxRes = data != null ? data.maxResonance : 10;
if (signalResonance.Value >= maxRes) return;
float buildRadius = data != null ? data.resonanceBuildRadius : 12f;
var nearby = Physics.OverlapSphere(transform.position, buildRadius);
bool enemyNearby = false;
foreach (var c in nearby)
{
var e = c.GetComponent<BaseHero>();
if (e != null && IsEnemy(e)) { enemyNearby = true; break; }
}
if (enemyNearby)
{
resonanceTimer += Time.deltaTime;
float buildTime = data != null ? data.resonanceBuildTime : 5f;
if (resonanceTimer >= buildTime)
{
signalResonance.Value++;
resonanceTimer = 0f;
}
}
else
{
// Drain slowly out of combat
if (Time.frameCount % 120 == 0 && signalResonance.Value > 0)
signalResonance.Value--;
}
}
void UpdateElectricalInterference()

{
// Stage 5 entities cause electrical systems to fail nearby
// Enemies near Cathedral have a periodic ability interference
float interferenceRadius = data != null ? data.electricalRadius : 8f;
float interferenceChance = data != null ? data.electricalChance : 0.08f;
electricalPulseTimer += Time.deltaTime;
if (electricalPulseTimer < 2f) return; // Check every 2 seconds
electricalPulseTimer = 0f;
var nearby = Physics.OverlapSphere(transform.position, interferenceRadius);
foreach (var c in nearby)
{
var e = c.GetComponent<BaseHero>();
if (e == null || !IsEnemy(e)) continue;
if (Random.value < interferenceChance)
{
// Brief ability interference — electrical disruption
e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
StatusEffectType.Silence, 0.3f, 0f, OwnerClientId);
ElectricalFlickerClientRpc(e.OwnerClientId);
}
}
}
[ClientRpc]
void ElectricalFlickerClientRpc(ulong targetClientId)
{
// Trigger screen flicker VFX for affected player
// UI system hooks in here
}
// Called by the kill system when Cathedral scores a kill
public void OnKillScored(Vector3 killLocation)
{
if (!IsServer) return;
if (drawingsLeft.Value <= 0) return;
drawingsLeft.Value--;
SpawnDrawingClientRpc(killLocation);
}
[ClientRpc]
void SpawnDrawingClientRpc(Vector3 location)
{
// Spawn the child's drawing collectible at kill location
// Interactable for 60 seconds — grants cosmetic memory fragment
// The drawing system hooks into the collectible/cosmetic manager
Debug.Log($"[CATHEDRAL] Drawing left at {location}. " +
$"Three sentences. They are designed to be remembered.");
}
// ─── Ability Dispatch ────────────────────────────────────────────────────
public override void CastAbility(int slot, Vector3 targetPos)
{
switch (slot)
{
case 0: CastSignalServer(); break;

case 1: CastArchitectureServer(targetPos); break;
case 2: CastSomethingTryingServer(); break;
case 3: CastFullCathedralServer(); break;
}
}
// ─────────────────────────────────────────────────────────────────────────
// Q — THE SIGNAL
// Cathedral emits a pulse of Stage 5 resonance in all directions.
// All nearby enemies are pulled toward Cathedral and take damage.
// Scales with Signal Resonance stacks:
// 0-3 stacks: standard pull and damage
// 4-7 stacks: wider radius, stronger pull
// 8-10 stacks: maximum radius, brief stun added, camera shake for all players
// After cast: resonance drops by 3 (the signal was expended).
// ─────────────────────────────────────────────────────────────────────────
public void CastSignalServer()
{
float mpCost = data != null ? data.signalMPCost : 80f;
if (qTimer > 0 || currentMP.Value < mpCost) return;
qTimer = data != null ? data.signalCooldown : 15f;
currentMP.Value -= mpCost;
int res = signalResonance.Value;
float radius = data != null ? data.signalBaseRadius : 8f;
float damage = data != null ? data.signalBaseDamage : 120f;
float pullDist = data != null ? data.signalPullDist : 3f;
// Scale with resonance
if (res >= 4) { radius *= 1.3f; damage *= 1.2f; pullDist *= 1.2f; }
if (res >= 8) { radius *= 1.5f; damage *= 1.5f; pullDist *= 1.5f; }
var hits = Physics.OverlapSphere(transform.position, radius);
foreach (var c in hits)
{
var e = c.GetComponent<BaseHero>();
if (e == null || !IsEnemy(e)) continue;
e.TakeDamageFrom(this, D(damage));
// Pull toward Cathedral
Vector3 pullDir = (transform.position - e.transform.position).normalized;
e.GetComponent<CharacterController>().Real()?.Move(pullDir * pullDist);
// Max resonance stun
if (res >= 8)
e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
StatusEffectType.Stun,
data != null ? data.signalMaxStunDur : 1.5f,
0f, OwnerClientId);
}
// Minions and monsters in the pulse take the hit too
HitUnits(hits, D(damage));
// Expend resonance
signalResonance.Value = Mathf.Max(0, signalResonance.Value - 3);
// Camera shake for all players at max resonance
if (res >= 8)

SignalMaxClientRpc();
}
[ClientRpc]
void SignalMaxClientRpc()
{
// Trigger camera shake and screen-edge corruption effect
// CameraShakeManager.Instance?.Shake(0.5f, 0.8f);
}
// ─────────────────────────────────────────────────────────────────────────
// W — ARCHITECTURE
// Cathedral drives an architectural spike into a single target.
// Massive single-target damage. Long stun. Short range — Cathedral
// must be close to use this, which is intentional.
// If the target is already pulled by THE SIGNAL: bonus damage.
// The stun duration scales with current Signal Resonance.
// ─────────────────────────────────────────────────────────────────────────
public void CastArchitectureServer(Vector3 target)
{
float mpCost = data != null ? data.architectureMPCost : 100f;
if (wTimer > 0 || currentMP.Value < mpCost) return;
wTimer = data != null ? data.architectureCooldown : 20f;
currentMP.Value -= mpCost;
float dmg = data != null ? data.architectureDamage : 80f;
float stunDur = data != null ? data.architectureStunBase : 1.5f;
// Stun scales with resonance
float stunScale = 1f + (signalResonance.Value * 0.1f);
stunDur *= stunScale;
var hits = Physics.OverlapSphere(target, data != null ? data.architectureRadius : 2f);
foreach (var c in hits)
{
var e = c.GetComponent<BaseHero>();
if (e == null || !IsEnemy(e)) continue;
// Bonus if they were recently pulled by Q
float finalDmg = dmg;
bool recentlyPulled = e.buffManager?.HasBuff("Signal_Pulled") ?? false;
if (recentlyPulled) finalDmg *= 1.4f;
e.TakeDamageFrom(this, D(finalDmg));
e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
StatusEffectType.Stun, stunDur, 0f, OwnerClientId);
// Only hit one target — this is precise
return;
}
// No champion close enough: spike the nearest minion or monster
HitUnits(hits, D(dmg), DamageType.Physical, 1, target);
}
// ─────────────────────────────────────────────────────────────────────────
// E — SOMETHING TRYING
// Cathedral reaches toward the nearest ally and heals them.
//
// This is the most important ability in the game.

//
// A Stage 5 entity — barely human in form, architectural, alien —
// still reaches toward someone who is hurt.
// Still tries to help.
// They don't know why they do it.
// Something in them remembers that this is what you do.
//
// Heals the nearest ally for a significant amount.
// If no ally is within range: Cathedral heals themselves instead —
// and the animation still plays. They still reached.
//
// Cooldown is longer than other abilities intentionally.
// It costs Cathedral something to do this.
// ─────────────────────────────────────────────────────────────────────────
public void CastSomethingTryingServer()
{
float mpCost = data != null ? data.somethingTryingMPCost : 120f;
if (eTimer > 0 || currentMP.Value < mpCost) return;
eTimer = data != null ? data.somethingTryingCooldown : 45f;
currentMP.Value -= mpCost;
float healAmount = data != null ? data.somethingTryingHeal : 350f;
float searchR = data != null ? data.somethingTryingRadius : 4f;
// Find nearest ally
var nearby = Physics.OverlapSphere(transform.position, searchR);
BaseHero nearestAlly = null;
float nearestDist = Mathf.Infinity;
foreach (var c in nearby)
{
var a = c.GetComponent<BaseHero>();
if (a == null || a == this) continue;
// Can heal anyone — not just own team. Cathedral doesn't have teams.
float dist = Vector3.Distance(transform.position, a.transform.position);
if (dist < nearestDist) { nearestDist = dist; nearestAlly = a; }
}
if (nearestAlly != null)
{
nearestAlly.Heal(healAmount);
SomethingTryingClientRpc(nearestAlly.NetworkObjectId);
}
else
{
// No one nearby. Cathedral heals themselves.
// The animation still plays. They still reached.
Heal(healAmount * 0.5f);
SomethingTryingClientRpc(NetworkObjectId);
}
}
[ClientRpc]
void SomethingTryingClientRpc(ulong targetNetObjId)
{
// Trigger "reach" animation toward target
// Animation system: Cathedral extends massive architectural arm

GetComponent<Animator>().Real()?.SetTrigger("SomethingTrying");
}
// ─────────────────────────────────────────────────────────────────────────
// R — FULL CATHEDRAL
// Once per match. Cannot be used again after activation.
//
// Cathedral achieves momentary full Stage 5 realization.
// For 6 seconds:
// - Becomes completely immune to damage
// - All nearby allies receive CATHEDRAL SURGE:
// +100% damage, +50% move speed, ability effects visually upgraded
// - Cathedral's own abilities are empowered (Signal hits harder,
// Architecture stuns for full map visibility)
// - Corruption fracture lines on ALL allies glow at full intensity
// - Every character on the map has a reaction voice line
//
// On expiry: Cathedral is severely weakened for 8 seconds
// (reduced to 20% damage dealt, 50% damage taken increase).
// Full realization costs something. It always does.
//
// AUDIO NOTE: When this activates, the CATHEDRAL ACTIVE music
// state triggers. This is the moment. Make it a moment.
// ─────────────────────────────────────────────────────────────────────────
public void CastFullCathedralServer()
{
float mpCost = data != null ? data.fullCathedralMPCost : 500f;
if (fullCathedralUsed.Value) return;
if (currentMP.Value < mpCost) return;
fullCathedralUsed.Value = true;
currentMP.Value -= mpCost;
StartCoroutine(FullCathedral());
}
IEnumerator FullCathedral()
{
surgeActive.Value = true;
float surgeDur = data != null ? data.surgeDuration : 6f;
float surgeRadius = data != null ? data.surgeRadius : 20f;
float afterDur = data != null ? data.surgeAfterDuration : 8f;
// Trigger the moment — audio, VFX, voice lines on all clients
FullCathedralActivateClientRpc();
// Immunity during surge
buffManager?.AddBuff("FullCathedral_Immunity", BuffType.ArmorBonus, 999f, surgeDur);
// Empower all nearby allies
var nearby = Physics.OverlapSphere(transform.position, surgeRadius);
foreach (var c in nearby)
{
var a = c.GetComponent<BaseHero>();
if (a == null || IsEnemy(a)) continue;
a.buffManager?.AddBuff("CathedralSurge_Damage",
BuffType.DamageBonus, 1.0f, surgeDur);
a.buffManager?.AddBuff("CathedralSurge_Speed",

BuffType.MoveSpeedBonus, 0.5f, surgeDur);
}
yield return new WaitForSeconds(surgeDur);
surgeActive.Value = false;
// Exhaustion aftermath
buffManager?.AddBuff("FullCathedral_Exhaust_Damage",
BuffType.DamageBonus, -0.8f, afterDur);
buffManager?.AddBuff("FullCathedral_Exhaust_Vuln",
BuffType.ArmorBonus, -0.5f, afterDur);
FullCathedralExhaustClientRpc();
}
[ClientRpc]
void FullCathedralActivateClientRpc()
{
// Trigger CATHEDRAL ACTIVE music state
// Trigger screen-edge corruption VFX for all players
// Trigger reaction voice lines for all characters on map
// CathedralMusicManager.Instance?.SetState(MusicState.CathedralActive);
GetComponent<Animator>().Real()?.SetTrigger("FullCathedral");
}
[ClientRpc]
void FullCathedralExhaustClientRpc()
{
// Return music to previous state
// Trigger exhaustion VFX
GetComponent<Animator>().Real()?.SetTrigger("CathedralExhaust");
}
// ─── Helpers ─────────────────────────────────────────────────────────────
/// <summary>
/// Cathedral's damage scales with Signal Resonance.
/// The more they've been in combat, the more powerful they are.
/// </summary>
float D(float baseDmg)
{
float resBonus = 1f + (signalResonance.Value *
(data != null ? data.resonanceDamagePerStack : 0.05f));
float buffMult = buffManager?.GetDamageMultiplier() ?? 1f;
return baseDmg * resBonus * buffMult;
}
void TickCooldowns()
{
if (qTimer > 0) qTimer -= CooldownDelta;
if (wTimer > 0) wTimer -= CooldownDelta;
if (eTimer > 0) eTimer -= CooldownDelta;
if (rTimer > 0) rTimer -= CooldownDelta;
}
// ─── Public Accessors ────────────────────────────────────────────────────
public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.signalCooldown :
15f) : 0f;

public float GetWCooldownPercent() => wTimer > 0 ? wTimer / (data != null ? data.architectureCooldown :
20f) : 0f;
public float GetECooldownPercent() => eTimer > 0 ? eTimer / (data != null ? data.somethingTryingCooldown :
45f) : 0f;
public bool IsSurgeActive() => surgeActive.Value;
public bool IsFullCathedralUsed() => fullCathedralUsed.Value;
public int GetDrawingsLeft() => drawingsLeft.Value;
public int GetResonance() => signalResonance.Value;

    // HUD cooldown sweep (0 = ready, 1 = just used). FULL CATHEDRAL is once per match.
    public override float GetCooldownRatio(int slot)
    {
        switch (slot) { case 0: return GetQCooldownPercent(); case 1: return GetWCooldownPercent(); case 2: return GetECooldownPercent(); case 3: return fullCathedralUsed.Value ? 1f : 0f; default: return 0f; }
    }

    public override float GetCooldownSeconds(int slot)
    {
        switch (slot) { case 0: return Mathf.Max(0f, qTimer); case 1: return Mathf.Max(0f, wTimer); case 2: return Mathf.Max(0f, eTimer); default: return 0f; }
    }

    /// <summary>Mana per ability, for the HUD buttons (same numbers the casts check).</summary>
    public override float GetManaCost(int slot)
    {
        switch (slot) { case 0: return data != null ? data.signalMPCost : 80f; case 1: return data != null ? data.architectureMPCost : 100f; case 2: return data != null ? data.somethingTryingMPCost : 120f; case 3: return data != null ? data.fullCathedralMPCost : 500f; default: return 0f; }
    }

}
