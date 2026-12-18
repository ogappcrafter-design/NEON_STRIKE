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
        // Anything already in one of the NetworkManager's prefab lists (Netcode's DefaultNetworkPrefabs holds
        // Projectile_Generic) is registered by Netcode itself. Checking Contains() alone isn't enough: on phones
        // this Awake can run before NetworkManager's, while those lists aren't loaded yet, and the prefab then got
        // registered twice ("duplicate GlobalObjectIdHash", the red bar on the main menu).
        var lists = nm.NetworkConfig?.Prefabs?.NetworkPrefabsLists;
        if (lists != null)
            foreach (var list in lists)
            {
                if (list == null) continue;
                foreach (var np in list.PrefabList)
                    if (np != null && np.Prefab != null) seen.Add(np.Prefab);
            }
        foreach (var p in prefabs)
        {
            if (p == null || !seen.Add(p)) continue;
            if (nm.NetworkConfig != null && nm.NetworkConfig.Prefabs != null && nm.NetworkConfig.Prefabs.Contains(p)) continue;
            try { nm.AddNetworkPrefab(p); }
            catch (System.Exception ex) { Debug.LogWarning($"[Registrar] {p.name}: {ex.Message}"); }
        }
    }
}
