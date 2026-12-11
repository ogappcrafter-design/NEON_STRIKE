using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;


/// <summary>
/// Registers every spawnable prefab with Netcode at startup (heroes, minions, projectiles, turrets).
/// Host and clients run the same build, so the lists match.
/// </summary>
public class NetworkPrefabRegistrar : MonoBehaviour
{
    public GameObject[] prefabs;

    void Awake()
    {
        var nm = GetComponent<NetworkManager>();
        if (nm == null || prefabs == null) return;

        // The same prefab can arrive twice: the list below repeats entries, and Netcode's own
        // auto-generated DefaultNetworkPrefabs list may already hold it. Registering a prefab twice
        // logs "duplicate GlobalObjectIdHash", so de-dupe by instance and skip anything already known.
        var seen = new System.Collections.Generic.HashSet<GameObject>();
        foreach (var p in prefabs)
        {
            if (p == null || !seen.Add(p)) continue;
            if (nm.NetworkConfig != null && nm.NetworkConfig.Prefabs != null && nm.NetworkConfig.Prefabs.Contains(p)) continue;
            try { nm.AddNetworkPrefab(p); }
            catch (System.Exception ex) { Debug.LogWarning($"[Registrar] {p.name}: {ex.Message}"); }
        }
    }
}
