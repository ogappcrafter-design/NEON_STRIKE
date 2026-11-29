using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// EXTRACTION POINT — Top lane major objective
// Spawns at 8:00. Once only. Replaced by Full Cathedral at 20:00.
// Reward: EXTRACTION BUFF — team-wide 20% damage boost for 3 minutes.
// ─────────────────────────────────────────────────────────────────────────────

public class ExtractionPoint : NetworkBehaviour
{
[Header("Extraction Point")]
public float spawnTime = 480f; // 8:00
public float captureTime = 30f; // 30s to capture
public float buffDuration = 180f; // 3 minutes
public float buffAmount = 0.20f; // +20% damage
public float contestRadius = 4f;
public NetworkVariable<bool> isActive = new NetworkVariable<bool>(false,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
public NetworkVariable<float> captureProgress = new NetworkVariable<float>(0f,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
public NetworkVariable<int> capturingTeam = new NetworkVariable<int>(-1,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
private bool captured;
public override void OnNetworkSpawn()
{
if (!IsServer) return;
StartCoroutine(WaitToSpawn());
}
private System.Collections.IEnumerator WaitToSpawn()
{
// Wait for match time to reach 8:00
while (GameManager.Instance == null ||
GameManager.Instance.gameTime.Value < spawnTime)
yield return new WaitForSeconds(1f);
isActive.Value = true;
SpawnClientRpc();
StartCoroutine(CaptureLoop());
}
private System.Collections.IEnumerator CaptureLoop()
{
while (!captured && isActive.Value)
{
// Count units per team in radius
int teamACount = 0, teamBCount = 0;
Collider[] hits = Physics.OverlapSphere(transform.position, contestRadius);
foreach (var col in hits)
{
BaseHero h = col.GetComponent<BaseHero>();
if (h == null) continue;
if (h.teamId.Value == 1) teamACount++;
else if (h.teamId.Value == 2) teamBCount++;
}
if (teamACount > teamBCount)
{
capturingTeam.Value = 1;
captureProgress.Value += Time.deltaTime;
}
else if (teamBCount > teamACount)
{
capturingTeam.Value = 2;

captureProgress.Value += Time.deltaTime;
}
else
{
// Contested or empty — no progress
}
if (captureProgress.Value >= captureTime)
{
captured = true;
AwardExtractionBuff(capturingTeam.Value);
CapturedClientRpc(capturingTeam.Value);
isActive.Value = false;
}
yield return null;
}
}
private void AwardExtractionBuff(int teamId)
{
var allHeroes = FindObjectsOfType<BaseHero>();
foreach (var hero in allHeroes)
{
if (hero.teamId.Value != teamId) continue;
hero.buffManager?.AddBuff("ExtractionPoint_Damage",
BuffType.DamageBonus, buffAmount, buffDuration);
}
}
[ClientRpc] private void SpawnClientRpc() { /* Spawn VFX + minimap ping */ }
[ClientRpc] private void CapturedClientRpc(int team) { /* Capture celebration VFX */ }
}
