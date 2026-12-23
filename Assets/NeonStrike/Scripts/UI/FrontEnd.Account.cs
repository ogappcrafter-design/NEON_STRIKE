using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────────────────────
//  ACCOUNTS — login / create account (after the ENTER screen, before the menu),
//  the profile page with picture picker, and the profile chip on the main menu.
// ─────────────────────────────────────────────────────────────────────────────
public partial class FrontEnd
{
    // Login
    bool authCreate, authBusy;
    TMP_InputField authEmail, authUser, authPass, authConfirm;
    RectTransform authEmailRt, authUserRt, authPassRt, authConfirmRt, authSubmitRt, authStatusRt, authRulesRt;
    TMP_Text authStatus, authSubmitText;
    Image tabLoginRim, tabCreateRim;
    TMP_Text tabLoginText, tabCreateText;

    // Profile
    Image profileBigArt;
    TMP_Text profileName, profileEmail, profileKind;
    RectTransform profileSignOut, profileUpgrade;
    readonly List<Image> avatarRims = new List<Image>();
    readonly List<string> avatarIds = new List<string>();

    // Menu chip
    Image chipArt;
    TMP_Text chipName;

    readonly Dictionary<string, Sprite> avatarCache = new Dictionary<string, Sprite>();
    Task<bool> resumeTask;

    Sprite Avatar(string id)
    {
        id = string.IsNullOrEmpty(id) ? "app" : id;
        if (!avatarCache.TryGetValue(id, out var s) || s == null) avatarCache[id] = s = NeonAccount.AvatarSprite(id);
        return s;
    }

    void StartAccountResume()
    {
        try { resumeTask = NeonAccount.ResumeAsync(); }
        catch (Exception e) { Debug.LogWarning("[Account] " + e.Message); resumeTask = Task.FromResult(false); }
        NeonAccount.Changed += RefreshAccountUi;
    }

    void OnDestroy() { NeonAccount.Changed -= RefreshAccountUi; CloseStoreEvents(); }

    /// <summary>Waits (briefly) for the saved session, then says where ENTER should go.</summary>
    IEnumerator ResolveEntryPage(Action<Page> done)
    {
        float t = 0f;
        while (resumeTask != null && !resumeTask.IsCompleted && t < 6f) { t += Time.unscaledDeltaTime; yield return null; }
        bool ok = resumeTask != null && resumeTask.IsCompleted && !resumeTask.IsFaulted && resumeTask.Result;
        done(ok && NeonAccount.SignedIn ? Page.Menu : Page.Login);
    }

    // ─────────────────────────────────────────────────────────────────────────
    void BuildLogin()
    {
        var page = NewPage(Page.Login);
        Fill(page, bgSprite, new Color(0.6f, 0.55f, 0.75f, 1));
        Img(R("Vignette", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(0, 0, 0, 0.6f)).raycastTarget = false;

        if (logoSprite != null)
        {
            var logo = Img(R("Logo", page, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -105), new Vector2(520, 170)), logoSprite, Color.white);
            logo.preserveAspect = true; logo.raycastTarget = false;
        }

        var card = R("Card", page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -95), new Vector2(900, 720));
        Img(card, whiteSprite, Panel);
        Frame(card, Cyan, 3);

        // Tabs
        var tabL = R("TabLogin", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-215, 285), new Vector2(400, 84));
        Img(tabL, whiteSprite, new Color(0.03f, 0.06f, 0.1f, 0.95f));
        tabLoginRim = Frame(tabL, Cyan, 2.5f);
        tabLoginText = Txt(tabL, "LOG IN", 34, Color.white, true);
        MakeButton(tabL, () => SetAuthMode(false));

        var tabC = R("TabCreate", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(215, 285), new Vector2(400, 84));
        Img(tabC, whiteSprite, new Color(0.08f, 0.03f, 0.1f, 0.95f));
        tabCreateRim = Frame(tabC, Pink, 2.5f);
        tabCreateText = Txt(tabC, "CREATE ACCOUNT", 34, Color.white, true);
        MakeButton(tabC, () => SetAuthMode(true));

        authEmail   = AuthField(card, "EMAIL", TMP_InputField.ContentType.EmailAddress, out authEmailRt);
        authUser    = AuthField(card, "USERNAME", TMP_InputField.ContentType.Alphanumeric, out authUserRt);
        authUser.contentType = TMP_InputField.ContentType.Standard; authUser.characterLimit = 16;
        authPass    = AuthField(card, "PASSWORD", TMP_InputField.ContentType.Password, out authPassRt);
        authConfirm = AuthField(card, "CONFIRM PASSWORD", TMP_InputField.ContentType.Password, out authConfirmRt);
        authEmail.text = PlayerPrefs.GetString("ns_last_email", "");

        authRulesRt = R("Rules", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 34));
        var rules = Txt(authRulesRt, "Password: " + NeonAccount.PasswordRules, 20, new Color(1, 1, 1, 0.55f), false);
        rules.enableAutoSizing = true; rules.fontSizeMin = 14; rules.fontSizeMax = 22;

        authStatusRt = R("Status", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 46));
        authStatus = Txt(authStatusRt, "", 24, Pink, true);
        authStatus.enableAutoSizing = true; authStatus.fontSizeMin = 15; authStatus.fontSizeMax = 26;

        authSubmitRt = R("Submit", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 96));
        Img(R("Fill", authSubmitRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, Acid).raycastTarget = false;
        Frame(authSubmitRt, new Color(0.75f, 1f, 0.65f, 1f), 3);
        authSubmitText = Txt(authSubmitRt, "LOG IN", 44, Ink, true);
        authSubmitText.characterSpacing = 6;
        MakeButton(authSubmitRt, SubmitAuth);

        // Guest
        var guest = R("Guest", page, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(380, 62));
        Img(guest, whiteSprite, new Color(0.04f, 0.04f, 0.08f, 0.85f));
        Frame(guest, new Color(1, 1, 1, 0.35f), 1.5f);
        Txt(guest, "PLAY AS GUEST", 26, new Color(1, 1, 1, 0.75f), true).characterSpacing = 4;
        MakeButton(guest, () => { if (!authBusy) StartCoroutine(GuestRoutine()); });

        SetAuthMode(false);
    }

    TMP_InputField AuthField(RectTransform parent, string placeholder, TMP_InputField.ContentType type, out RectTransform rt)
    {
        rt = R(placeholder, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740, 80));
        Img(rt, whiteSprite, new Color(0.02f, 0.04f, 0.08f, 0.95f));
        Frame(rt, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f), 2);

        var view = R("Viewport", rt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-48, -10));
        view.gameObject.AddComponent<RectMask2D>();

        var ph = R("Placeholder", view, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
        ph.text = placeholder; ph.fontSize = 30; ph.color = new Color(1, 1, 1, 0.35f);
        ph.alignment = TextAlignmentOptions.MidlineLeft; ph.raycastTarget = false; ph.characterSpacing = 4;
        NeonStyle.StyleText(ph, false);

        var txt = R("Text", view, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
        txt.fontSize = 30; txt.color = Color.white; txt.alignment = TextAlignmentOptions.MidlineLeft;
        txt.enableWordWrapping = false; txt.raycastTarget = false;
        NeonStyle.StyleText(txt, false);

        var f = rt.gameObject.AddComponent<TMP_InputField>();
        f.textViewport = view; f.textComponent = txt; f.placeholder = ph;
        f.contentType = type; f.lineType = TMP_InputField.LineType.SingleLine;
        f.caretColor = Cyan; f.customCaretColor = true; f.caretWidth = 3;
        f.selectionColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f);
        f.onSelect.AddListener(_ => NeonZap.Fire((RectTransform)f.transform, Cyan, 0.5f));
        return f;
    }

    void SetAuthMode(bool create)
    {
        if (authBusy) return;
        authCreate = create;
        float y = 175f;
        Action<RectTransform, bool, float> Place = (rt, show, step) =>
        {
            rt.gameObject.SetActive(show);
            if (!show) return;
            rt.anchoredPosition = new Vector2(0, y); y -= step;
        };
        Place(authEmailRt, true, create ? 94 : 104);
        Place(authUserRt, create, 94);
        Place(authPassRt, true, create ? 94 : 90);
        Place(authConfirmRt, create, 70);
        Place(authRulesRt, create, 44);
        Place(authStatusRt, true, create ? 76 : 120);
        authSubmitRt.anchoredPosition = new Vector2(0, create ? Mathf.Min(y, -265) : -195);
        authSubmitText.text = create ? "CREATE" : "LOG IN";
        authStatus.text = "";

        var lit = new Color(1, 1, 1, 1f); var dim = new Color(1, 1, 1, 0.4f);
        tabLoginText.color = create ? dim : lit;  tabCreateText.color = create ? lit : dim;
        tabLoginRim.color  = create ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.2f) : Cyan;
        tabCreateRim.color = create ? Pink : new Color(Pink.r, Pink.g, Pink.b, 0.2f);
    }

    void SubmitAuth()
    {
        if (authBusy) return;
        string email = authEmail.text.Trim(), pw = authPass.text;
        string err = NeonAccount.CheckEmail(email);
        if (err == null && authCreate) err = NeonAccount.CheckUsername(authUser.text);
        if (err == null && authCreate) err = NeonAccount.CheckPassword(pw);
        if (err == null && authCreate && pw != authConfirm.text) err = "Passwords don't match.";
        if (err == null && !authCreate && pw.Length == 0) err = "Enter your password.";
        if (err != null) { AuthError(err); return; }
        StartCoroutine(AuthRoutine(email, pw));
    }

    void AuthError(string msg)
    {
        authStatus.color = Pink; authStatus.text = msg;
        StartCoroutine(Punch(authStatus.rectTransform, 1.08f, 0.2f));
    }

    IEnumerator AuthRoutine(string email, string pw)
    {
        authBusy = true;
        authStatus.color = Cyan; authStatus.text = authCreate ? "CREATING YOUR ACCOUNT…" : "SIGNING IN…";
        Task work;
        try { work = authCreate ? NeonAccount.SignUpAsync(email, authUser.text.Trim(), pw) : NeonAccount.SignInAsync(email, pw); }
        catch (Exception e) { work = Task.FromException(e); }
        while (!work.IsCompleted) yield return null;
        authBusy = false;
        if (work.IsFaulted || work.IsCanceled)
        {
            AuthError(NeonAccount.Friendly(work.Exception ?? new Exception("cancelled")));
            yield break;
        }
        PlayerPrefs.SetString("ns_last_email", email);
        authPass.text = ""; authConfirm.text = "";
        authStatus.text = "";
        yield return Flash(0.4f, 0.2f);
        if (authCreate) { pendingTutorial = true; Go(Page.Profile); ShowToast("Welcome, " + NeonAccount.Current.username + "! Pick your picture."); }
        else { Go(Page.Menu); ShowToast("Welcome back, " + NeonAccount.Current.username + "."); }
    }

    IEnumerator GuestRoutine()
    {
        authBusy = true;
        authStatus.color = Cyan; authStatus.text = "ENTERING AS GUEST…";
        var work = NeonAccount.GuestAsync();
        while (!work.IsCompleted) yield return null;
        authBusy = false;
        authStatus.text = "";
        Go(Page.Menu);
    }

    // ─────────────────────────────────────────────────────────────────────────
    void BuildProfile()
    {
        var page = NewPage(Page.Profile);
        Fill(page, bgSprite, new Color(0.55f, 0.5f, 0.7f, 1));
        Header(page, "YOUR PROFILE", LeaveProfile);

        // Left: who you are
        var card = R("Card", page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-600, -70), new Vector2(560, 800));
        Img(card, whiteSprite, Panel);
        Frame(card, Pink, 3);
        AvatarCircle(card, new Vector2(0, 205), 300, out profileBigArt);
        profileName = Txt(R("Name", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(-50, 90)), "", 62, Cyan, true);
        profileName.enableWordWrapping = false;
        profileEmail = Txt(R("Email", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -62), new Vector2(-50, 40)), "", 24, new Color(1, 1, 1, 0.6f), false);
        profileKind = Txt(R("Kind", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -105), new Vector2(-50, 36)), "", 22, Gold, true);
        profileKind.characterSpacing = 4; profileKind.enableAutoSizing = true; profileKind.fontSizeMin = 14; profileKind.fontSizeMax = 22;

        profileUpgrade = R("Upgrade", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 205), new Vector2(420, 84));
        Img(profileUpgrade, whiteSprite, new Color(0, 0.2f, 0.25f, 0.95f));
        Frame(profileUpgrade, Cyan, 3);
        Txt(profileUpgrade, "CREATE ACCOUNT", 34, Color.white, true);
        MakeButton(profileUpgrade, () => { SetAuthMode(true); Go(Page.Login); });

        profileSignOut = R("SignOut", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 95), new Vector2(420, 84));
        Img(profileSignOut, whiteSprite, new Color(0.2f, 0.02f, 0.08f, 0.95f));
        Frame(profileSignOut, Pink, 3);
        Txt(profileSignOut, "SIGN OUT", 34, Color.white, true);
        MakeButton(profileSignOut, () =>
        {
            NeonAccount.SignOut();
            SetAuthMode(false);
            Go(Page.Login);
        });

        // Right: picture picker
        var pick = R("Picker", page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(290, -70), new Vector2(1120, 800));
        Img(pick, whiteSprite, Panel);
        Frame(pick, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), 3);
        var title = Txt(R("Title", pick, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -62), new Vector2(-60, 80)), "PICK YOUR PICTURE", 50, Color.white, true);
        title.characterSpacing = 8; title.enableWordWrapping = false;

        avatarIds.Clear(); avatarRims.Clear();
        avatarIds.Add("app");
        var names = new List<string>();
        foreach (var tex in Resources.LoadAll<Texture2D>("Portraits")) names.Add(tex.name);
        names.Sort(StringComparer.OrdinalIgnoreCase);
        avatarIds.AddRange(names);
        foreach (var it in NeonStore.Items)            // icons from the store (locked until bought)
            if (it.kind == NeonStore.Kind.Icon && NeonStore.HasArt(it)) avatarIds.Insert(1, it.id);

        var grid = R("Grid", pick, Vector2.zero, Vector2.one, new Vector2(0, -55), new Vector2(-60, -170));
        var scroll = grid.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
        grid.gameObject.AddComponent<RectMask2D>();
        Img(grid, whiteSprite, new Color(0, 0, 0, 0)).raycastTarget = true;
        var content = R("Content", grid, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1);
        scroll.content = content; scroll.viewport = grid;

        const int cols = 5; const float tile = 178, gap = 26;
        float rowW = cols * tile + (cols - 1) * gap;
        int rows = (avatarIds.Count + cols - 1) / cols;
        content.sizeDelta = new Vector2(0, rows * (tile + gap) + gap);
        for (int i = 0; i < avatarIds.Count; i++)
        {
            int c = i % cols, r = i / cols;
            string id = avatarIds[i];
            var t = R("Av_" + id, content, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                      new Vector2(-rowW / 2 + tile / 2 + c * (tile + gap), -(gap + tile / 2 + r * (tile + gap))), new Vector2(tile, tile));
            Img(t, whiteSprite, Ink);
            var art = Img(R("Art", t, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8)), Avatar(id), Color.white);
            art.raycastTarget = false; art.preserveAspect = false;
            CropToSquare(art);
            Frame(t, new Color(1, 1, 1, 0.2f), 1);
            var sel = Frame(t, Acid, 3);
            sel.enabled = false;
            avatarRims.Add(sel);
            NeonStyle.AddGloss(t);
            var label = Txt(R("Label", t, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 16), new Vector2(0, 30)), id == "app" ? "WE WHO REMAIN" : NeonStore.Find(id) != null ? NeonStore.Find(id).title : "", 16, Color.white, true);
            label.enableWordWrapping = false;
            MakeButton(t, () => PickAvatar(id));
        }

        var done = R("Done", pick, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(380, 88));
        Img(R("Fill", done, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, Acid).raycastTarget = false;
        Frame(done, new Color(0.75f, 1f, 0.65f, 1f), 3);
        Txt(done, "DONE", 44, Ink, true).characterSpacing = 8;
        MakeButton(done, LeaveProfile);
    }

    void PickAvatar(string id)
    {
        if (NeonAccount.Current == null) return;
        var item = NeonStore.Find(id);
        if (item != null && !NeonStore.Owns(id)) { ShowToast(item.title + " is in the STORE."); return; }
        _ = NeonAccount.SetAvatarAsync(id);
        StartCoroutine(Punch(profileBigArt.rectTransform, 1.1f, 0.2f));
    }

    /// <summary>Shows a portrait as a square by trimming the long side (no stretching).</summary>
    static void CropToSquare(Image img)
    {
        var s = img.sprite;
        if (s == null) return;
        var tex = s.texture;
        float side = Mathf.Min(tex.width, tex.height);
        // Portraits: keep the face (upper part); landscape: keep the middle
        float x = (tex.width - side) * 0.5f;
        float y = tex.height > tex.width ? tex.height - side - (tex.height - side) * 0.15f : 0f;
        img.sprite = Sprite.Create(tex, new Rect(x, Mathf.Max(0, y), side, side), new Vector2(0.5f, 0.5f), 100f);
    }

    RectTransform AvatarCircle(RectTransform parent, Vector2 pos, float size, out Image art)
    {
        var holder = R("Avatar", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        var maskImg = holder.gameObject.AddComponent<Image>();
        maskImg.sprite = NeonStyle.Circle; maskImg.raycastTarget = false;
        holder.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        art = Img(R("Art", holder, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), Avatar("app"), Color.white);
        art.raycastTarget = false;
        CropToSquare(art);

        var deco = R("Deco", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        var gloss = Img(R("Gloss", deco, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), NeonStyle.OrbSheen, new Color(1, 1, 1, 0.55f));
        gloss.raycastTarget = false;
        var ring = Img(R("Ring", deco, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(size * 0.2f, size * 0.2f)), NeonStyle.OrbRim, Cyan);
        ring.raycastTarget = false;
        return holder;
    }

    void BuildProfileChip(RectTransform menuPage)
    {
        var chip = R("ProfileChip", menuPage, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-235, -168), new Vector2(390, 90));
        Img(chip, whiteSprite, Panel);
        Frame(chip, new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f), 2.5f);
        AvatarCircle(chip, new Vector2(-138, 0), 72, out chipArt);
        chipName = Txt(R("Name", chip, Vector2.zero, Vector2.one, new Vector2(48, 11), new Vector2(-130, -36)), "", 34, Color.white, true);
        chipName.alignment = TextAlignmentOptions.Left; chipName.enableWordWrapping = false;
        chipName.enableAutoSizing = true; chipName.fontSizeMin = 18; chipName.fontSizeMax = 34;
        var sub = Txt(R("Sub", chip, Vector2.zero, Vector2.one, new Vector2(48, -22), new Vector2(-130, -60)), "PROFILE  ›", 18, Cyan, true);
        sub.alignment = TextAlignmentOptions.Left; sub.characterSpacing = 6;
        MakeButton(chip, () => Go(Page.Profile));
    }

    void RefreshAccountUi()
    {
        var p = NeonAccount.Current;
        string name = p != null ? p.username : "GUEST";
        string av = p != null ? p.avatar : "app";
        bool guest = NeonAccount.State != NeonAccount.Kind.Account;

        if (chipName != null) chipName.text = name.ToUpperInvariant();
        if (chipArt != null) { chipArt.sprite = Avatar(av); CropToSquare(chipArt); }
        if (profileBigArt != null) { profileBigArt.sprite = Avatar(av); CropToSquare(profileBigArt); }
        if (profileName != null) profileName.text = name.ToUpperInvariant();
        if (profileEmail != null) profileEmail.text = guest ? "Not signed in" : p.email;
        if (profileKind != null) profileKind.text = guest ? "GUEST · CREATE AN ACCOUNT TO KEEP YOUR PROFILE" : "OPERATIVE ACCOUNT";
        if (profileUpgrade != null) profileUpgrade.gameObject.SetActive(guest);
        if (profileSignOut != null) profileSignOut.GetComponentInChildren<TMP_Text>().text = guest ? "EXIT GUEST" : "SIGN OUT";
        RefreshStore();
        for (int i = 0; i < avatarRims.Count; i++) avatarRims[i].enabled = avatarIds[i] == av;
    }
}
