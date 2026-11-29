# NEON STRIKE — Laptop Day Guide

From "I just got a computer" to "I'm playing my game against bots", step by step.
Plan on about 2 hours, mostly downloads.

---

## Phase 1 — Install (once)

1. **Unity Hub**: download from unity.com/download and install it. Sign in (free Personal license).
2. In Unity Hub: **Installs ▸ Install Editor ▸ Unity 2022.3 LTS** (newest 2022.3.x).
   - On the modules screen, tick **Android Build Support**, including both sub-items
     (**OpenJDK** and **Android SDK & NDK Tools**). You need these for the APK/AAB.
3. **Projects ▸ New project ▸ "3D (URP)"** template. Name it `NeonStrike`. Create.
   - URP gives you the glow/bloom the neon style needs. The plain "3D" template also works, but it looks flatter.

## Phase 2 — Packages (once)

In Unity: **Window ▸ Package Manager**.

4. Top-left dropdown **Packages: Unity Registry**. Search and **Install**:
   - **Netcode for GameObjects** (`com.unity.netcode.gameobjects`, any 1.x version, 1.8+ preferred)
   - **Unity Transport** (usually comes with Netcode automatically)
5. **Window ▸ TextMeshPro ▸ Import TMP Essential Resources**. Click **Import**.
   *(Skip this and all the UI text is invisible.)*

## Phase 3 — Drop in the code

6. Unzip `NeonStrike_Unity.zip`. Inside is a folder `Assets/NeonStrike`.
7. Drag the **NeonStrike** folder into Unity's **Project** window, onto **Assets**.
   You should end up with `Assets/NeonStrike/Scripts/...`.
8. Wait for the compile spinner (bottom-right) to finish. Open **Window ▸ General ▸ Console**.
   - **Success** = no red errors. Yellow warnings are fine.
   - If you see red: screenshot the first red line and send it to Claude.

## Phase 4 — One click

9. A new menu appears at the top: **NEON STRIKE**. Click **NEON STRIKE ▸ Build Everything**.
10. Wait for the progress bar (1–3 minutes). It builds:
    50 hero prefabs, minions, The Strip map, towers, both Nexus cores, The Channel,
    jungle camps, the Cathedral Signal, Lullaby's, Kuro's, Nana's Two Blocks,
    NetworkManager, HUD, launcher menu, NavMesh, camera, and the Android/Play Store settings.
11. When it says "Let's go", the scene `Assets/NeonStrike/Scenes/TheStrip` is open and saved.

## Phase 5 — Play

12. Press **▶ Play** (top center).
13. Pick a hero with ◀ ▶ and tap **SOLO VS BOTS**.
14. Controls in the editor: **WASD** moves (keyboard fallback), or drag the on-screen joystick with the mouse.
    Click the ability buttons. Hold **ATTACK**.
15. What you should see: your colored capsule, 9 bots, minion waves every 30 s down all 3 lanes,
    towers shooting minions first and you if you dive, the HUD clock running.

**It's grey capsules.** That's correct. Real art replaces the capsules without touching any code.

## Phase 6 — Play on your phone

16. **File ▸ Build Settings ▸ Android ▸ Switch Platform.**
17. Plug in your phone (enable **Developer Options ▸ USB debugging** on the phone first).
18. **Build And Run**. To test quickly, untick "Build App Bundle" in Build Settings so you get an APK.
    For the Play Store, leave it ticked so you get an `.aab`.

## Phase 7 — Two phones, same Wi-Fi

19. Phone A: **HOST**. Find its IP (Settings ▸ Wi-Fi ▸ your network ▸ IP address).
20. Phone B: type that IP in the box and tap **JOIN**.

## Phase 8 — Go online (later)

Internet play (not just same Wi-Fi) needs **Unity Relay + Lobby** (Unity Gaming Services, free tier).
That's a separate session with Claude: dashboard setup, then about 150 lines of code swapping the IP box for "Find Match".

## Phase 9 — Google Play (when it's ready)

- **Edit ▸ Project Settings ▸ Player ▸ Android ▸ Publishing Settings ▸ Keystore Manager**.
  Create a new keystore. **Back it up in 2 places. Lose it and you can never update the app.**
- The build tool already set: package `com.outboxenter.neonstrike`, IL2CPP, ARM64, landscape,
  App Bundle, and **symbols.zip** (upload it to Play Console so crash reports are readable).
- Upload to **Internal testing** first, never straight to production.

---

## Putting your art in (when models exist)

1. Import the model (`.fbx`) into `Assets/NeonStrike/Art/Heroes/<Name>/`.
2. Open the hero prefab in `Assets/NeonStrike/Prefabs/Heroes/`.
3. Drag the model in as a **child** of the prefab root. Delete the capsule's Mesh Renderer on the root.
4. Leave every script on the root alone. Done.

**Your T-pose sheets → models:** Meshy.ai or Tripo3D (image → 3D, some free credits),
then **Mixamo** (free) for auto-rigging + run/idle/attack animations.
Or hand the sheets to a freelance modeler. A stylized mobile hero is roughly 8k–15k triangles.
