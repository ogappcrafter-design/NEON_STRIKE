# NEON STRIKE: Laptop Day Guide

From "I just got a computer" to "my game is in Google Play internal testing", step by step.
Plan on about 2–3 hours. Most of that is downloads and Unity's first import.

**You don't need Android Studio.** It can't open a Unity project. Unity builds the Play Store
file (`.aab`) itself, with the Android tools Unity Hub installs for you.

---

## Phase 1: Install (once)

1. **Unity Hub**: download from unity.com/download and install it. Sign in (the free Personal license is fine).
2. **GitHub Desktop**: download from desktop.github.com and sign in with your GitHub account
   (ogappcrafter-design). This is how you'll pull in every update Claude pushes.

## Phase 2: Get the project (once)

3. In GitHub Desktop: **File ▸ Clone repository ▸ GitHub.com** tab ▸ pick **NEON_STRIKE**.
   - Local path: keep it short, like `C:\NeonStrike` on Windows or `~/NeonStrike` on a Mac.
     Windows chokes on long folder paths. Click **Clone**. It's about 200 MB.
4. Top bar **Current branch ▸ phone-build**. Everything lives on that branch.

## Phase 3: Open it in Unity (once)

5. Unity Hub ▸ **Projects ▸ Add ▸ Add project from disk** ▸ pick the `NeonStrike` folder (the one
   that has `Assets`, `Packages` and `ProjectSettings` inside).
6. Hub will say the editor **2022.3.62f3** isn't installed. Click **Install version 2022.3.62f3**.
   On the modules screen tick **Android Build Support** *and both items under it*
   (**OpenJDK** and **Android SDK & NDK Tools**). Finish the install.
7. Click the project to open it. **The first open takes 10–30 minutes** while Unity imports all the art.
   That's normal. Don't close it.
8. **Window ▸ General ▸ Console**. **Success** = no red errors (yellow warnings are fine).
   If there's red: screenshot the first red line and send it to Claude.

## Phase 4: Build the game

9. Top menu **NEON STRIKE ▸ Build Everything**. Wait for the progress bar (a few minutes).
   It generates the heroes, the map, the HUD, the menus, and sets the Google Play settings:
   package **com.floatskyward.neonstrike**, target **Android 16 (API level 36)**, IL2CPP, ARM64, landscape.
10. If Unity pops up **"Android SDK is outdated / Update Android SDK"**, click **Update**. Play needs API 36.
11. Press **▶ Play** (top center) to test in the editor. Drag the joystick with the mouse.

## Phase 5: Your signing key (once, and the most important step)

Google Play only accepts builds signed with **your** key. The cloud test builds use a debug key, and Play rejects those.

12. **Edit ▸ Project Settings ▸ Player** ▸ Android tab (the robot icon) ▸ **Publishing Settings** ▸
    **Keystore Manager** ▸ **Keystore... ▸ Create New ▸ Anywhere**.
13. Save it **outside the project folder**, for example `Documents\keys\neonstrike-upload.keystore`.
    *The repo is public now: a key inside the project folder is one slip away from the internet.*
14. Pick a keystore password. Then **Add Key**: alias `upload`, its own password, your name.
    Click **Add Key**. When Unity asks to use it as the project keystore, click **Yes**.
15. **Back up the keystore file and both passwords in 2 places** (a USB stick and your Google Drive).
    Google can reset a lost upload key, but it takes days. Losing it means no updates until then.
16. Unity forgets the passwords every time it restarts. When you build, re-type them in Publishing Settings.

## Phase 6: Build the Play Store file

17. **File ▸ Build Settings ▸ Android**. If it isn't the active platform, click **Switch Platform**.
18. Tick **Build App Bundle (Google Play)**. Click **Build**. Save it as `NeonStrike.aab` (anywhere).
19. You get two files: `NeonStrike.aab` (the game) and `NeonStrike-…-symbols.zip` (crash reports
    you can actually read; the Play Console asks for it).
20. **Every upload after the first:** Project Settings ▸ Player ▸ Other Settings ▸ **Bundle Version Code**,
    raise it by 1. Play rejects a number it has seen before.

*Quick phone test instead:* untick **Build App Bundle** so you get an `.apk`, turn on
**Developer options ▸ USB debugging** on your phone, plug it in, then **Build And Run**.

## Phase 7: Google Play internal testing

21. play.google.com/console ▸ **Create app** ▸ name **Neon Strike**, **Game**, **Free**. Accept the declarations.
22. **Testing ▸ Internal testing ▸ Create new release.** When it asks about app signing, let Google manage it
    (the default). Upload `NeonStrike.aab`, add a release note, then **Next ▸ Save and publish**.
23. **Testers** tab: make an email list with your own Gmail (plus anyone you trust). Copy the
    **opt-in link**, open it on your phone, then install from the Play Store page it opens.
24. Upload the symbols: **App bundle explorer** ▸ your version ▸ **Downloads** ▸ **Native debug symbols** ▸ upload the `symbols.zip`.
25. The Dashboard lists anything else Play wants before a wider release (content rating, data safety,
    privacy policy, target audience). Fill in each one as it asks.

## When Claude pushes an update

GitHub Desktop ▸ **Fetch origin ▸ Pull**. Back in Unity: **NEON STRIKE ▸ Build Everything**, raise
the Bundle Version Code by 1, re-type the keystore passwords, then **Build**.

## Already checked in the cloud build (Dec 21)

- Targets Android 16 (API 36): what Play requires of new apps since Aug 31, 2026.
- All native libraries are aligned for 16 KB memory pages, which Play also requires.
- No signing keys, passwords or API keys anywhere in the repo history.
