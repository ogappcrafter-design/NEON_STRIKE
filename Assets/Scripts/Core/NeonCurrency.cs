// Assets/Scripts/Core/NeonCurrency.cs
// Neon Strike — NEON CURRENCY
// Per-hero in-match economy ("Neon" = gold). Server-authoritative.
// Earned from minion kills, hero kills/assists, objectives and passive trickle.
// Spent in the Shop (ACQUISITION / THE MARKET) on items.
using UnityEngine;
using Unity.Netcode;

public class NeonCurrency : NetworkBehaviour
{
    public NetworkVariable<int> neon = new NetworkVariable<int>(
        500, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

    public NetworkVariable<int> totalEarned = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

    [Header("Reward Values")]
    public int meleeMinionReward = 21;
    public int casterMinionReward = 14;
    public int heroKillReward = 300;
    public float passiveTrickle = 2.5f;   // per second

    private float trickleAccumulator;
    private BuffManager buffs;

    void Awake() => buffs = GetComponent<BuffManager>();

    void Update()
    {
        if (!IsServer) return;
        trickleAccumulator += passiveTrickle * Time.deltaTime;
        if (trickleAccumulator >= 1f)
        {
            int whole = Mathf.FloorToInt(trickleAccumulator);
            trickleAccumulator -= whole;
            AwardNeon(whole);
        }
    }

    public void AwardNeon(float amount)
    {
        if (!IsServer || amount <= 0f) return;
        float mult = buffs != null ? buffs.GetNeonGenerationMultiplier() : 1f;
        int a = Mathf.RoundToInt(amount * mult);
        neon.Value += a;
        totalEarned.Value += a;
    }

    public void OnMinionKill(bool melee)
        => AwardNeon(melee ? meleeMinionReward : casterMinionReward);

    public void OnHeroKill() => AwardNeon(heroKillReward);

    /// <summary>Attempt to spend. Returns false if insufficient.</summary>
    public bool TrySpend(int cost)
    {
        if (!IsServer || neon.Value < cost) return false;
        neon.Value -= cost;
        return true;
    }
}
