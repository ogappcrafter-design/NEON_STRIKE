// Assets/Scripts/Mobile/ReconnectManager.cs
// Neon Strike — RECONNECT MANAGER (mobile resilience)
//
// On a phone, losing the connection is normal, not exceptional: an incoming
// call, the player switching apps, a lift, or a WiFi→cellular handoff all drop
// the socket mid-match. A mobile MOBA that ends the match on a 4-second blip is
// unshippable, so the client must expect to come back.
//
// This handles the client half:
//   • Retries with exponential backoff + jitter (never a tight reconnect loop —
//     that drains battery and hammers the server when it is already struggling).
//   • Treats app backgrounding/foregrounding as a first-class event: Android
//     suspends the socket, so on resume we verify the connection and rejoin.
//   • Surfaces state so the HUD can show "Reconnecting… (2/6)" instead of a
//     frozen screen.
//   • Gives up cleanly after maxAttempts and routes back to the menu.
//
// The server half (the match must survive and hold the player's slot) lives in
// the backend session + the Unity dedicated server; see docs/MOBILE_SETUP.md.
using System;
using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class ReconnectManager : MonoBehaviour
{
    public static ReconnectManager Instance { get; private set; }

    public enum State { Connected, Reconnecting, Failed, Offline }

    [Header("Retry policy")]
    public int maxAttempts = 6;
    public float baseDelay = 1.0f;      // seconds; doubles each attempt
    public float maxDelay = 12f;
    [Tooltip("Random 0..jitter seconds added per attempt so clients don't retry in lockstep.")]
    public float jitter = 0.4f;

    [Header("Behaviour")]
    [Tooltip("Verify the connection when the app returns to the foreground.")]
    public bool reconnectOnResume = true;
    [Tooltip("Scene to load when reconnection is abandoned.")]
    public string fallbackScene = "MainMenu";

    /// <summary>Fired on every state change (hook the HUD banner to this).</summary>
    public event Action<State, int> OnStateChanged;   // (state, attempt)

    public State Current { get; private set; } = State.Connected;
    public int Attempt { get; private set; }

    private Coroutine loop;
    private bool intentionalLeave;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null)
        {
            nm.OnClientDisconnectCallback += HandleDisconnect;
            nm.OnClientConnectedCallback += HandleConnected;
        }
    }

    void OnDestroy()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null)
        {
            nm.OnClientDisconnectCallback -= HandleDisconnect;
            nm.OnClientConnectedCallback -= HandleConnected;
        }
    }

    /// <summary>Call before quitting to the menu so we don't try to reconnect.</summary>
    public void LeaveIntentionally()
    {
        intentionalLeave = true;
        StopLoop();
        SetState(State.Offline, 0);
    }

    // ── Connection events ───────────────────────────────────────────────────
    private void HandleConnected(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || clientId != nm.LocalClientId) return;
        StopLoop();
        Attempt = 0;
        SetState(State.Connected, 0);
    }

    private void HandleDisconnect(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        // Only react to *our* disconnect (the server also reports other clients').
        if (nm.IsServer && clientId != nm.LocalClientId) return;
        if (intentionalLeave) return;
        BeginReconnect();
    }

    public void BeginReconnect()
    {
        if (loop != null) return;                 // already trying
        loop = StartCoroutine(ReconnectLoop());
    }

    private IEnumerator ReconnectLoop()
    {
        var nm = NetworkManager.Singleton;
        for (Attempt = 1; Attempt <= maxAttempts; Attempt++)
        {
            SetState(State.Reconnecting, Attempt);

            // Exponential backoff with jitter.
            float delay = Mathf.Min(maxDelay, baseDelay * Mathf.Pow(2f, Attempt - 1))
                          + UnityEngine.Random.Range(0f, jitter);
            yield return new WaitForSecondsRealtime(delay);

            if (nm == null) break;
            if (nm.IsConnectedClient) { SetState(State.Connected, 0); loop = null; yield break; }

            // Don't stack transports: fully shut down before dialing again.
            if (nm.IsClient || nm.IsListening) nm.Shutdown();
            yield return new WaitForSecondsRealtime(0.25f);

            bool started = false;
            try { started = nm.StartClient(); }
            catch (Exception e) { Debug.LogWarning($"[reconnect] StartClient threw: {e.Message}"); }

            if (started)
            {
                // Give the handshake a window before judging it failed.
                float t = 0f;
                while (t < 5f && !nm.IsConnectedClient) { t += Time.unscaledDeltaTime; yield return null; }
                if (nm.IsConnectedClient)
                {
                    SetState(State.Connected, 0);
                    loop = null;
                    yield break;
                }
            }
        }

        SetState(State.Failed, Attempt);
        loop = null;
        if (!string.IsNullOrEmpty(fallbackScene))
            SceneLoader.Load(fallbackScene);
    }

    private void StopLoop()
    {
        if (loop != null) { StopCoroutine(loop); loop = null; }
    }

    // ── Android lifecycle ───────────────────────────────────────────────────
    void OnApplicationPause(bool paused)
    {
        if (!reconnectOnResume || intentionalLeave) return;
        if (paused) return;                       // going to background: nothing to do

        // Returning to foreground — Android may have torn the socket down while
        // suspended without ever delivering a disconnect callback.
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsClient && !nm.IsConnectedClient)
            BeginReconnect();
    }

    private void SetState(State s, int attempt)
    {
        Current = s;
        OnStateChanged?.Invoke(s, attempt);
    }
}
