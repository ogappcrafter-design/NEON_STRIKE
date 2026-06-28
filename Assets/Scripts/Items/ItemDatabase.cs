// Assets/Scripts/Items/ItemDatabase.cs
// Neon Strike — ITEM DATABASE
// Scene/asset registry resolving itemID -> ItemData. RPCs pass item IDs
// (strings) rather than ScriptableObject references, which Netcode can't
// serialize; the server looks up the definition here.
using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "ItemDatabase", menuName = "NEON STRIKE/Item Database")]
public class ItemDatabase : ScriptableObject
{
    public static ItemDatabase Instance { get; private set; }

    public List<ItemData> items = new List<ItemData>();
    private Dictionary<string, ItemData> byId;

    public void Build()
    {
        byId = new Dictionary<string, ItemData>();
        foreach (var it in items)
            if (it != null && !string.IsNullOrEmpty(it.itemID))
                byId[it.itemID] = it;
        Instance = this;
    }

    public ItemData Get(string id)
    {
        if (byId == null) Build();
        return byId.TryGetValue(id, out var it) ? it : null;
    }
}
