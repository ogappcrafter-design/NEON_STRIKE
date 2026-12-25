// Assets/NeonStrike/Scripts/Core/UnitLayers.cs
// We Who Remain — physics layers for units.
//
// Heroes walk straight through minions, like League (Kayla, Dec 19: minions were shoving her into a tower).
// Heroes sit on layer 8 and minions on layer 9, and those two layers never collide, so a hero's controller is
// never pushed out of a minion's capsule. Everything else is untouched: hits, abilities and projectiles find
// minions with overlap queries and triggers on other layers, which this doesn't affect. Minions still step
// aside for heroes, through the NavMeshObstacle every hero carries (see BaseHero.OnNetworkSpawn).
using UnityEngine;

public static class UnitLayers
{
    public const int Heroes = 8;
    public const int Minions = 9;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup() => Physics.IgnoreLayerCollision(Heroes, Minions, true);
}
