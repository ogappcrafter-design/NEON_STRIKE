// Assets/Scripts/Game/MatchBootstrap.cs
// Neon Strike — MATCH BOOTSTRAP
// Server-side glue that starts the match once both teams are present. Waits for
// the expected player count, then transitions GameManager into PRE_GAME → IN_GAME
// (a short countdown), which kicks off minion waves, objectives, and map events.
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class MatchBootstrap : NetworkBehaviour
{
    [Header("Match")]
    public int expectedPlayers = 10;
    public float preGameCountdown = 5f;

    public override void OnNetworkSpawn()
    {
        if (IsServer) StartCoroutine(WaitAndStart());
    }

    private IEnumerator WaitAndStart()
    {
        GameManager.Instance?.SetState(GameState.PreGame);

        // Wait until everyone has connected (or a timeout safety net).
        float timeout = 60f;
        while (NetworkManager.Singleton.ConnectedClients.Count < expectedPlayers && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        // Short pre-game countdown at the fountain.
        yield return new WaitForSeconds(preGameCountdown);

        GameManager.Instance?.StartMatch();   // -> IN_GAME; spawners/events read this
    }
}
