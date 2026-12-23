using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Player accounts: email + password sign-up and log-in, a username and a profile
/// picture. Built on Unity Authentication (already linked for join codes), with
/// the profile kept in Unity Cloud Save so it follows the player to a new phone.
///
/// Unity's username/password login only allows 20-character usernames, so the
/// email is turned into a fixed 20-character login id behind the scenes. The
/// player only ever types their email.
/// </summary>
public static class NeonAccount
{
    [Serializable]
    public class Profile
    {
        public string username = "Guest";
        public string email = "";
        public string avatar = "app";     // "app" = the game icon, otherwise a portrait name e.g. "oracle"
        public int leaves;                // matches left early / AFK (LeaverPenalty)
        public long lockedUntil;          // matchmaking lockout end, unix seconds
    }

    public enum Kind { None, Guest, Account }

    public static Profile Current { get; private set; }
    public static Kind State { get; private set; } = Kind.None;
    public static bool SignedIn => State != Kind.None;
    public static event Action Changed;

    const string KindKey = "ns_acct_kind";
    const string CacheKey = "ns_acct_profile_";

    // ── Rules shown to the player (match Unity's own password policy) ─────────
    public const string PasswordRules = "8-30 characters with an uppercase, a lowercase, a number and a symbol";

    public static string CheckEmail(string email)
    {
        email = (email ?? "").Trim();
        if (email.Length == 0) return "Enter your email.";
        if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return "That email doesn't look right.";
        return null;
    }

    public static string CheckUsername(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length < 3 || name.Length > 16) return "Username must be 3-16 characters.";
        if (!Regex.IsMatch(name, @"^[A-Za-z0-9_\.\-]+$")) return "Username: letters, numbers, _ . - only (no spaces).";
        return null;
    }

    public static string CheckPassword(string pw)
    {
        pw = pw ?? "";
        if (pw.Length < 8 || pw.Length > 30 || !Regex.IsMatch(pw, "[A-Z]") || !Regex.IsMatch(pw, "[a-z]") ||
            !Regex.IsMatch(pw, "[0-9]") || !Regex.IsMatch(pw, "[^A-Za-z0-9]"))
            return "Password needs " + PasswordRules + ".";
        return null;
    }

    static string LoginId(string email)
    {
        using (var sha = SHA256.Create())
        {
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
            var sb = new StringBuilder("ns");
            for (int i = 0; sb.Length < 20; i++) sb.Append(hash[i].ToString("x2"));
            return sb.ToString(0, 20);
        }
    }

    public static async Task InitAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
    }

    // ── Session ──────────────────────────────────────────────────────────────

    /// <summary>Picks up where the player left off (account or guest). False = show the login screen.</summary>
    public static async Task<bool> ResumeAsync()
    {
        string kind = PlayerPrefs.GetString(KindKey, "");
        if (kind != "account" && kind != "guest") return false;
        try
        {
            await InitAsync();
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn)
            {
                if (!auth.SessionTokenExists) return false;
                await auth.SignInAnonymouslyAsync();           // with a cached session this signs back into the same player
            }
            State = kind == "account" ? Kind.Account : Kind.Guest;
            Current = LoadCache() ?? new Profile();
            Raise();
            _ = RefreshFromCloudAsync();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Account] resume failed: " + e.Message);
            if (kind == "guest") { GoOfflineGuest(); return true; }
            return false;
        }
    }

    public static async Task SignUpAsync(string email, string username, string password)
    {
        await InitAsync();
        var auth = AuthenticationService.Instance;
        string id = LoginId(email);
        if (auth.IsSignedIn && State == Kind.Guest)
            await auth.AddUsernamePasswordAsync(id, password);   // keeps everything the guest already earned
        else
        {
            if (auth.IsSignedIn) auth.SignOut(true);
            await auth.SignUpWithUsernamePasswordAsync(id, password);
        }
        State = Kind.Account;
        PlayerPrefs.SetString(KindKey, "account");
        Current = new Profile { username = username.Trim(), email = email.Trim(), avatar = Current != null ? Current.avatar : "app" };
        SaveCache();
        Raise();
        await SaveAsync();
        try { await auth.UpdatePlayerNameAsync(Current.username); } catch (Exception e) { Debug.LogWarning("[Account] player name: " + e.Message); }
    }

    public static async Task SignInAsync(string email, string password)
    {
        await InitAsync();
        var auth = AuthenticationService.Instance;
        if (auth.IsSignedIn) auth.SignOut(true);
        await auth.SignInWithUsernamePasswordAsync(LoginId(email), password);
        State = Kind.Account;
        PlayerPrefs.SetString(KindKey, "account");
        Current = LoadCache() ?? new Profile { username = email.Split('@')[0], email = email.Trim() };
        Raise();
        await RefreshFromCloudAsync();
    }

    public static async Task GuestAsync()
    {
        try
        {
            await InitAsync();
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
            State = Kind.Guest;
            PlayerPrefs.SetString(KindKey, "guest");
            Current = LoadCache() ?? new Profile();
            Raise();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Account] offline guest: " + e.Message);
            GoOfflineGuest();                                // no signal: bots still work
        }
    }

    static void GoOfflineGuest()
    {
        State = Kind.Guest;
        PlayerPrefs.SetString(KindKey, "guest");
        Current = new Profile();
        Raise();
    }

    public static void SignOut()
    {
        try { if (UnityServices.State == ServicesInitializationState.Initialized) AuthenticationService.Instance.SignOut(true); }
        catch (Exception e) { Debug.LogWarning("[Account] sign out: " + e.Message); }
        PlayerPrefs.DeleteKey(KindKey);
        State = Kind.None;
        Current = null;
        Raise();
    }

    public static async Task SetAvatarAsync(string avatar)
    {
        if (Current == null) return;
        Current.avatar = avatar;
        SaveCache();
        Raise();
        if (State == Kind.Account) await SaveAsync();
    }

    /// <summary>Leave count + lockout end, kept with the account so a reinstall doesn't clear them.</summary>
    public static void SaveConduct(int leaves, long lockedUntil)
    {
        if (Current == null) return;
        Current.leaves = leaves;
        Current.lockedUntil = lockedUntil;
        SaveCache();
        if (State == Kind.Account) _ = SaveAsync();
    }

    // ── Cloud Save (REST, player-scoped token) ──────────────────────────────
    [Serializable] class SetItem { public string key = "profile"; public Profile value; }
    [Serializable] class GetItem { public string key; public Profile value; }
    [Serializable] class GetResp { public GetItem[] results; }

    static string ItemsUrl
    {
        get
        {
            var auth = AuthenticationService.Instance;
            return $"https://cloud-save.services.api.unity.com/v1/data/projects/{Application.cloudProjectId}/players/{auth.PlayerId}/items";
        }
    }

    static async Task SaveAsync()
    {
        try
        {
            var body = JsonUtility.ToJson(new SetItem { value = Current });
            using (var req = new UnityWebRequest(ItemsUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
                await Send(req);
                if (req.result != UnityWebRequest.Result.Success)
                    Debug.LogWarning($"[Account] cloud save failed ({req.responseCode}): {req.downloadHandler.text}");
            }
        }
        catch (Exception e) { Debug.LogWarning("[Account] cloud save: " + e.Message); }
    }

    static async Task RefreshFromCloudAsync()
    {
        if (State != Kind.Account) return;
        try
        {
            using (var req = UnityWebRequest.Get(ItemsUrl + "?keys=profile"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
                await Send(req);
                if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[Account] cloud load failed ({req.responseCode})"); return; }
                var resp = JsonUtility.FromJson<GetResp>(req.downloadHandler.text);
                if (resp?.results == null) return;
                foreach (var it in resp.results)
                    if (it.key == "profile" && it.value != null && !string.IsNullOrEmpty(it.value.username))
                    {
                        Current = it.value;
                        SaveCache();
                        Raise();
                    }
            }
        }
        catch (Exception e) { Debug.LogWarning("[Account] cloud load: " + e.Message); }
    }

    static Task Send(UnityWebRequest req)
    {
        var tcs = new TaskCompletionSource<bool>();
        req.timeout = 12;
        req.SendWebRequest().completed += _ => tcs.TrySetResult(true);
        return tcs.Task;
    }

    // ── Local cache (instant profile on launch, offline-friendly) ───────────
    static string CachePlayerKey()
    {
        try { return CacheKey + (AuthenticationService.Instance.PlayerId ?? "local"); }
        catch { return CacheKey + "local"; }
    }

    static void SaveCache()
    {
        if (Current == null) return;
        PlayerPrefs.SetString(CachePlayerKey(), JsonUtility.ToJson(Current));
        PlayerPrefs.Save();
    }

    static Profile LoadCache()
    {
        var json = PlayerPrefs.GetString(CachePlayerKey(), "");
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<Profile>(json); } catch { return null; }
    }

    static void Raise() { try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }

    // ── Errors in plain English ─────────────────────────────────────────────
    public static string Friendly(Exception e)
    {
        var inner = e is AggregateException ag && ag.InnerException != null ? ag.InnerException : e;
        string m = (inner?.Message ?? "").ToLowerInvariant();
        if (m.Contains("already exists") || m.Contains("username exists") || m.Contains("entity_exists"))
            return "That email already has an account. Tap LOG IN instead.";
        if (m.Contains("invalid username or password") || m.Contains("wrong_username_password") || m.Contains("unauthorized") || m.Contains("invalid_password"))
            return "Wrong email or password.";
        if (m.Contains("password") && (m.Contains("requirement") || m.Contains("invalid")))
            return "Password needs " + PasswordRules + ".";
        if (m.Contains("not enabled") || m.Contains("disabled") || m.Contains("provider"))
            return "Email login isn't switched on yet (Unity dashboard → Player Authentication → Username & Password).";
        if (m.Contains("network") || m.Contains("connect") || m.Contains("timeout") || m.Contains("host"))
            return "No connection. Check your signal and try again.";
        if (m.Contains("too many") || m.Contains("rate"))
            return "Too many tries. Wait a minute and try again.";
        return "Couldn't sign in: " + (inner?.Message ?? "unknown error");
    }

    /// <summary>Loads the picture for an avatar id ("app" or a portrait name).</summary>
    public static Sprite AvatarSprite(string id)
    {
        Texture2D tex = null;
        if (!string.IsNullOrEmpty(id) && id != "app") tex = Resources.Load<Texture2D>("Portraits/" + id);
        if (tex == null && !string.IsNullOrEmpty(id)) tex = Resources.Load<Texture2D>("Avatars/" + id);   // store icons
        if (tex == null) tex = Resources.Load<Texture2D>("Avatars/app");
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
