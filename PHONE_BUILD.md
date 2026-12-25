# WE WHO REMAIN: Build It From Your Phone

GitHub's servers install Unity, generate the whole game (heroes, The Strip map,
HUD, bots), and hand you an APK you can install on your phone. No laptop needed.

This branch (`phone-build`) is the new project. Your `main` branch, with the old
code, is untouched.

---

## One-time setup (about 10 minutes)

### 1. Make sure you have a Unity account
Go to **id.unity.com** and sign up with an email and password. It's free.
If you already have an account, just make sure you know the password.

> **Two-factor login breaks this.** The cloud build logs in with only your email
> and password. If your Unity account has two-factor authentication turned on,
> turn it off at id.unity.com > Security, or tell Claude and we'll switch to a
> different login method.

### 2. Give GitHub your Unity login (stored encrypted, never shown again)
On your phone, use Chrome with **Desktop site** turned on (the GitHub app doesn't
show Settings).

1. Open **github.com/ogappcrafter-design/NEON_STRIKE**
2. Tap **Settings** (the gear tab at the top)
3. In the left menu: **Secrets and variables** > **Actions**
4. Tap **New repository secret**
   - Name: `UNITY_EMAIL`
   - Secret: the email you use for Unity
   - Tap **Add secret**
5. Tap **New repository secret** again
   - Name: `UNITY_PASSWORD`
   - Secret: your Unity password
   - Tap **Add secret**

The names have to be exactly that: all caps, with underscores.

### 3. Start the build
1. Tap the **Actions** tab
2. Tap the newest **Build Android APK** run. It'll show a yellow warning that
   says the secrets weren't set yet; that's normal.
3. Tap **Re-run all jobs**

Or just tell Claude "secrets are in" and Claude will kick off a fresh build.

---

## Getting the game onto your phone

1. The first build takes **45 to 90 minutes**, because GitHub installs Unity from
   scratch. Later builds are faster because the project cache is saved.
2. When the run has a green check, scroll to the bottom of the run page to
   **Artifacts** and tap **WeWhoRemain-APK**. It downloads as a `.zip`.
3. Open the zip in your Files app and tap `WeWhoRemain.apk`.
4. Android will ask to allow installs from this source. Allow it, then
   **Install**.
5. Open **We Who Remain** > pick a hero > **SOLO VS BOTS**.

## What you'll see

A **greybox** build: colored capsules for heroes, simple blocks for towers and
the map. All the real systems are running: 50 heroes' abilities, minions, towers,
bots, leveling, gold, the Corruption system, and the HUD. Art goes in later.
This build is for testing **feel**: movement, ability aim, and bot fights.

## If the build fails

Tell Claude. The run page has a **unity-logs** artifact containing the exact
errors. This is the first time the code meets the real Unity compiler, so a
round of fixes is expected and normal.

## Costs and limits

- **Free.** Private repos get 2,000 GitHub Actions minutes a month, which is
  roughly 20 to 40 builds.
- Each APK download link lasts 14 days.
- This is a **debug-signed test build**. Play Store releases use the `.aab` and
  your own signing key (see LAPTOP_DAY.md, Phase 7).
