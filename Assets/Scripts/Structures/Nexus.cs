// Assets/Scripts/Structures/Nexus.cs
// Neon Strike — NEXUS
// The win-condition structure. Each team has one:
//   Strip team        → "The Mainframe"
//   Architecture team → "The Signal Tower"
// Destroying the enemy Nexus ends the match. Optionally gated behind inhibitors.
using UnityEngine;

public class Nexus : Structure
{
    [Header("Nexus")]
    public string nexusName = "The Mainframe";
    [Tooltip("If true, all of this team's inhibitors must be down before the Nexus is vulnerable.")]
    public bool requiresInhibitorsDown = false;
    public Inhibitor[] guardingInhibitors;

    public override void ApplyDamage(float amount, DamageType type, ulong sourceClientId)
    {
        if (requiresInhibitorsDown && !AllInhibitorsDown()) return; // invulnerable
        base.ApplyDamage(amount, type, sourceClientId);
    }

    private bool AllInhibitorsDown()
    {
        if (guardingInhibitors == null) return true;
        foreach (var inh in guardingInhibitors)
            if (inh != null && inh.IsAlive) return false;
        return true;
    }

    protected override void OnDestroyed(ulong sourceClientId)
    {
        base.OnDestroyed(sourceClientId);
        // The match is over — the winning team is whoever is NOT this Nexus's team.
        NeonTeam winner = team == NeonTeam.Strip ? NeonTeam.Architecture : NeonTeam.Strip;
        GameManager.Instance?.EndMatch(winner);
    }
}
