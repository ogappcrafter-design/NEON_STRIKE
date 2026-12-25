// Assets/NeonStrike/Scripts/UI/DamageNumbers.cs
// We Who Remain — floating damage and heal numbers.
//
// Like League, you only see the numbers that matter to you:
//   • damage YOU deal (white for basic attacks, orange for physical abilities,
//     violet for magic, pale gold for true damage)
//   • damage you TAKE (red, with a minus)
//   • healing you receive (green, with a plus)
//
// The server adds hits up for a moment so damage-over-time shows as a few
// readable numbers instead of a flood, then sends each number only to the
// players it belongs to (one tiny unreliable message, no RPC per hit).
// Bots never get numbers.

using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public static class DamageNumbers
{
    public enum Kind : byte { Basic, Physical, Magic, True, Heal }

    /// <summary>Set by BaseHero while a basic attack lands, so it shows white.</summary>
    public static bool BasicAttack;

    const string Msg = "NS_DamageNumber";
    const float DamageWindow = 0.3f;     // hits closer together than this merge into one number
    const float HealWindow   = 0.6f;
    const float InstantMin   = 5f;       // a real hit after a quiet moment shows right away

    // ─────────────────────────────────────────────────────────────────────────
    //  SERVER
    // ─────────────────────────────────────────────────────────────────────────

    class Pending
    {
        public NetworkBehaviour target;
        public Vector3 pos;
        public float amount, firstAt, lastSend = -100f, lastTouch;
        public Kind kind;
        public ulong toSource = ulong.MaxValue, toVictim = ulong.MaxValue, targetId;
    }

    static readonly Dictionary<(ulong, ulong, byte), Pending> pending = new Dictionary<(ulong, ulong, byte), Pending>();
    static readonly List<(ulong, ulong, byte)> stale = new List<(ulong, ulong, byte)>();
    static readonly List<ulong> sendTo = new List<ulong>();
    static ServerRunner serverRunner;

    /// <summary>Server: something took damage. Safe to call every frame for damage over time.</summary>
    public static void Report(NetworkBehaviour target, Vector3 pos, float amount, BaseHero source, DamageType type)
    {
        if (target == null || amount <= 0f || !IsServer()) return;
        ulong toSource = source != null && !source.isBot ? source.OwnerClientId : ulong.MaxValue;
        var victim = target as BaseHero;
        ulong toVictim = victim != null && !victim.isBot ? victim.OwnerClientId : ulong.MaxValue;
        if (toSource == ulong.MaxValue && toVictim == ulong.MaxValue) return;

        Kind k = BasicAttack ? Kind.Basic
               : type == DamageType.Magic ? Kind.Magic
               : type == DamageType.True ? Kind.True
               : Kind.Physical;
        Add(target, pos, amount, k, toSource, toVictim, source != null ? source.NetworkObjectId : ulong.MaxValue);
    }

    /// <summary>Server: a hero was healed by this much (already capped at max HP).</summary>
    public static void ReportHeal(BaseHero target, float amount)
    {
        if (target == null || target.isBot || amount <= 0f || !IsServer()) return;
        Add(target, target.transform.position, amount, Kind.Heal, ulong.MaxValue, target.OwnerClientId, ulong.MaxValue);
    }

    static bool IsServer()
    {
        var nm = NetworkManager.Singleton;
        return nm != null && nm.IsServer;
    }

    static void Add(NetworkBehaviour target, Vector3 pos, float amount, Kind k, ulong toSource, ulong toVictim, ulong sourceId)
    {
        var key = (target.NetworkObjectId, sourceId, (byte)k);
        if (!pending.TryGetValue(key, out var p))
        {
            p = new Pending();
            pending[key] = p;
        }
        if (p.amount <= 0f) p.firstAt = Time.time;
        p.target = target; p.pos = pos; p.kind = k;
        p.targetId = target.NetworkObjectId;
        p.toSource = toSource; p.toVictim = toVictim;
        p.amount += amount;
        p.lastTouch = Time.time;

        float window = k == Kind.Heal ? HealWindow : DamageWindow;
        if (p.amount >= InstantMin && Time.time - p.lastSend >= window) Flush(p);

        if (serverRunner == null)
        {
            var go = new GameObject("Damage Numbers (server)");
            Object.DontDestroyOnLoad(go);
            serverRunner = go.AddComponent<ServerRunner>();
        }
    }

    static void Flush(Pending p)
    {
        int shown = Mathf.RoundToInt(p.amount);
        p.amount = 0f;
        p.lastSend = Time.time;
        if (shown < 1) return;
        Vector3 pos = p.target != null ? p.target.transform.position : p.pos;
        Send(pos, shown, p.kind, p.targetId, p.toSource, p.toVictim);
    }

    static void Send(Vector3 pos, int amount, Kind k, ulong targetId, ulong toSource, ulong toVictim)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return;
        sendTo.Clear();
        bool shownHere = false;
        for (int i = 0; i < 2; i++)
        {
            ulong id = i == 0 ? toSource : toVictim;
            if (id == ulong.MaxValue || sendTo.Contains(id)) continue;
            if (nm.IsHost && id == nm.LocalClientId)
            {
                if (!shownHere) Show(pos, amount, k, targetId);
                shownHere = true;
                continue;
            }
            if (nm.ConnectedClients.ContainsKey(id)) sendTo.Add(id);
        }
        if (sendTo.Count == 0 || nm.CustomMessagingManager == null) return;

        using (var w = new FastBufferWriter(32, Allocator.Temp))
        {
            w.WriteValueSafe(pos);
            w.WriteValueSafe(amount);
            w.WriteValueSafe((byte)k);
            w.WriteValueSafe(targetId);
            nm.CustomMessagingManager.SendNamedMessage(Msg, sendTo, w, NetworkDelivery.Unreliable);
        }
    }

    class ServerRunner : MonoBehaviour
    {
        void Update()
        {
            if (!IsServer()) { pending.Clear(); return; }
            float now = Time.time;
            stale.Clear();
            foreach (var kv in pending)
            {
                var p = kv.Value;
                float window = p.kind == Kind.Heal ? HealWindow : DamageWindow;
                if (p.amount > 0f && now - p.firstAt >= window && now - p.lastSend >= window) Flush(p);
                if (p.amount <= 0f && now - p.lastTouch > 3f) stale.Add(kv.Key);
            }
            foreach (var k in stale) pending.Remove(k);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT
    // ─────────────────────────────────────────────────────────────────────────

    static CustomMessagingManager registeredOn;

    /// <summary>Hook up the receiver for this session (called when heroes spawn).</summary>
    public static void EnsureHandler()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsClient || nm.CustomMessagingManager == null) return;
        if (ReferenceEquals(registeredOn, nm.CustomMessagingManager)) return;
        nm.CustomMessagingManager.RegisterNamedMessageHandler(Msg, OnMessage);
        registeredOn = nm.CustomMessagingManager;
    }

    static void OnMessage(ulong sender, FastBufferReader reader)
    {
        try
        {
            reader.ReadValueSafe(out Vector3 pos);
            reader.ReadValueSafe(out int amount);
            reader.ReadValueSafe(out byte k);
            reader.ReadValueSafe(out ulong targetId);
            Show(pos, amount, (Kind)k, targetId);
        }
        catch (System.Exception e) { Debug.LogWarning("Damage number dropped: " + e.Message); }
    }

    static readonly Color BasicCol    = new Color(1f, 1f, 1f);
    static readonly Color PhysicalCol = new Color(1f, 0.62f, 0.16f);
    static readonly Color MagicCol    = new Color(0.86f, 0.45f, 1f);
    static readonly Color TrueCol     = new Color(1f, 0.93f, 0.62f);
    static readonly Color HealCol     = new Color(0.3f, 1f, 0.38f);
    static readonly Color TakenCol    = new Color(1f, 0.24f, 0.24f);

    class Popup
    {
        public RectTransform rt;
        public TextMeshProUGUI text;
        public Vector3 world;
        public float start, size, drift;
        public bool live;
    }

    static readonly List<Popup> popups = new List<Popup>();
    static ClientRunner clientRunner;
    static int side;

    /// <summary>Draw one number above a world position.</summary>
    public static void Show(Vector3 worldPos, int amount, Kind k, ulong targetId)
    {
        if (amount < 1) return;
        EnsureClientRunner();

        bool onMe = false;
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.LocalClient != null && nm.LocalClient.PlayerObject != null)
            onMe = nm.LocalClient.PlayerObject.NetworkObjectId == targetId;

        Popup p = null;
        foreach (var q in popups) if (!q.live) { p = q; break; }
        if (p == null)
        {
            if (popups.Count >= 48) { p = popups[0]; popups.RemoveAt(0); popups.Add(p); }   // recycle the oldest
            else { p = Build(); popups.Add(p); }
        }

        string s = k == Kind.Heal ? "+" + amount : onMe ? "-" + amount : amount.ToString();
        Color c = k == Kind.Heal ? HealCol
                : onMe ? TakenCol
                : k == Kind.Basic ? BasicCol
                : k == Kind.Magic ? MagicCol
                : k == Kind.True ? TrueCol
                : PhysicalCol;
        float size = k == Kind.Basic ? 30f : 34f;
        if (k != Kind.Heal && amount >= 300) size = 44f;
        else if (k != Kind.Heal && amount >= 150) size = 38f;

        p.text.text = s;
        p.text.color = c;
        p.size = size;
        p.world = worldPos + Vector3.up * 2.3f;
        p.start = Time.time;
        side = (side + 1) % 3;
        p.drift = (side - 1) * 22f + Random.Range(-8f, 8f);
        p.live = true;
        p.rt.gameObject.SetActive(true);
    }

    static Popup Build()
    {
        var go = new GameObject("Number", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(clientRunner.canvasRt, false);
        rt.sizeDelta = new Vector2(220, 60);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.outlineWidth = 0.28f;
        t.outlineColor = new Color32(0, 0, 0, 230);
        go.SetActive(false);
        return new Popup { rt = rt, text = t };
    }

    static void EnsureClientRunner()
    {
        if (clientRunner != null) return;
        var go = new GameObject("Damage Numbers", typeof(RectTransform));
        Object.DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;                               // over health bars, under the HUD
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        clientRunner = go.AddComponent<ClientRunner>();
        clientRunner.canvasRt = go.GetComponent<RectTransform>();
    }

    class ClientRunner : MonoBehaviour
    {
        public RectTransform canvasRt;
        const float Life = 1.0f;

        void LateUpdate()
        {
            Camera cam = Camera.main;
            float now = Time.time;
            foreach (var p in popups)
            {
                if (!p.live) continue;
                float t = (now - p.start) / Life;
                if (t >= 1f || cam == null) { p.live = false; p.rt.gameObject.SetActive(false); continue; }

                Vector3 screen = cam.WorldToScreenPoint(p.world);
                if (screen.z <= 0f) { p.rt.gameObject.SetActive(false); continue; }
                if (!p.rt.gameObject.activeSelf) p.rt.gameObject.SetActive(true);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out Vector2 local);

                float ease = 1f - (1f - t) * (1f - t);                       // fast up, slow settle
                p.rt.anchoredPosition = local + new Vector2(p.drift * ease, 95f * ease);
                float pop = t < 0.12f ? Mathf.Lerp(1.45f, 1f, t / 0.12f) : 1f;
                p.text.fontSize = p.size * pop;
                var c = p.text.color;
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                p.text.color = c;
            }
        }
    }
}
