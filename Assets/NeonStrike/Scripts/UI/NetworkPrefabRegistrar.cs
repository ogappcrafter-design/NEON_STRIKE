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
        foreach (var p in prefabs)
        {
            if (p == null) continue;
            try { nm.AddNetworkPrefab(p); }
            catch (System.Exception ex) { Debug.LogWarning($"[Registrar] {p.name}: {ex.Message}"); }
        }
    }
}
