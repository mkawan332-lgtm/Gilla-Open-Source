<p align="center">
  <img src=".github/claudes-plan-banner.png" alt="Claudes Plan" width="100%">
</p>

<p align="center">
  <a href="https://github.com/stripesvr/Gilla-Open-Source/stargazers"><img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/stars.svg" alt="Stars" height="68"></a>
  <a href="https://github.com/stripesvr/Gilla-Open-Source/forks"><img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/forks.svg" alt="Forks" height="68"></a>
  <img src="https://gilla-stat-tiles.wannabeweirdguy.workers.dev/views.svg" alt="Views" height="68">
</p>

## $\color{#D97757}{\textsf{Project Summary}}$

- $\color{#D97757}{\textsf{Monsters}}$ that hunt, grab and tear players apart, and you can play as one
- $\color{#D97757}{\textsf{Game modes}}$, including Be The Monster and Don't Splash
- $\color{#D97757}{\textsf{Gold{,} bolts and torn-off body parts}}$ you can grab and throw
- $\color{#D97757}{\textsf{Doors}}$ that crush your arms off
- $\color{#D97757}{\textsf{A shop}}$ with colours, cosmetics and a size menu
- $\color{#D97757}{\textsf{An in-game computer}}$ join codes, change your color, and more!
- $\color{#D97757}{\textsf{A jukebox}}$ you can carry around that plays songs for the whole room

## $\color{#D97757}{\textsf{Android build (no VR)}}$

This fork is a **normal flat-screen Android game**: no VR, no OpenXR, no Meta Quest SDK.

What was removed:

| Removed | Where |
|---------|-------|
| OpenXR + XR Management packages | `Packages/manifest.json`, `Assets/XR/`, `Assets/MonoBehaviour/* Android.asset` |
| Meta Quest Platform SDK (`com.meta.xr.sdk.platform`) | `Packages/manifest.json`, `Assets/Resources/OculusPlatformSettings.asset` |
| Legacy VR modules (`com.unity.modules.xr`, `com.unity.modules.vr`) | `Packages/manifest.json` |
| VR head tracking / controllers (`TrackedPose`, `SnapTurn`) | disabled in `Assets/Scenes/Main.unity` and `Loading.unity` |
| Quest-only build step (`GillaXRSetup`), Vulkan-only forcing | `Assets/Editor/GillaBuild.cs` |
| Oculus login / Meta store code | `GillaMeta.cs`, `GillaPurchases.cs` (purchases now run on coins via the server) |
| XR foveation + per-eye mirror rendering | `GillaPerformance.cs`, `MirrorSurface.cs` |

What replaced them:

- **`Assets/Scripts/XRShim/LegacyXRInput.cs`** - a tiny inert stand-in for the legacy XR input
  API, so the ~45 game scripts that still ask about head/hands/controllers compile unchanged
  and always answer "no headset" (exactly how the desktop build already behaved). Haptics
  become a short, throttled phone buzz.
- **`Assets/Scripts/Assembly-CSharp/TouchControls.cs`** - touchscreen controls:
  - left thumb: virtual joystick to move (push full tilt to run)
  - drag anywhere free: look around
  - **JUMP**, **GRAB** (hold to pick up the item under the crosshair / monster grab) and
    **LIGHT** (headlamp) buttons on the right
  - tap the world: clicks at the touch point (door buttons, computer, shop...) - taps are
    mirrored into a virtual mouse because all of those interactions already raycast through
    `Mouse.current`
- **`DesktopTestRig`** now also runs on Android and feeds the same movement/jump/grip paths
  the keyboard rig used on PC, so the game logic is untouched.
- `GillaManifest` guarantees the `INTERNET`, `RECORD_AUDIO` and `VIBRATE` permissions.

Everything else is preserved: maps, characters, models, animations, textures, Photon
multiplayer, PlayFab and the original quality/performance settings (bloom off, baked lamps
off, mobile URP asset, ARM64, stripped engine code).

## $\color{#D97757}{\textsf{Getting started}}$

1. Install Unity **6000.3.27f1** with **Android Build Support** (the first import downloads
   the remaining packages - OpenXR and Meta SDK are gone, so it is lighter than before).
2. Clone this repo and add the folder in Unity Hub.
3. Open `Assets/Scenes/Loading.unity` and press Play (desktop: WASD + mouse; the touch UI
   only appears on touch devices).

### Build the APK

- Menu: **Gilla > Build Android APK**, or from the command line:
  `-executeMethod GillaBuild.Apk`
- Output: `Build/GillaRedux.apk` (relative to the project folder)
- Targets ARM64, minSdk 26, default graphics APIs (Vulkan + OpenGL ES), landscape only.

## $\color{#D97757}{\textsf{Online setup}}$

The private keys and backend aren't included. To play online, add your own free IDs:

| Setting | File |
|---------|------|
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdFusion`) |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` (`AppIdVoice`) |
| PlayFab title ID | `Assets/Resources/PlayFabSharedSettings.asset` (`TitleId`) |

## $\color{#D97757}{\textsf{Notes}}$

This is a hobby project, so it's not perfect. Some textures and shaders are approximations of
the original, and some systems are still rough. Bug reports, fixes and ideas are welcome.

- Voice chat asks for the microphone once on first launch (the game requests the permission
  itself; denying it just mutes you).
- Haptics use the phone's vibration motor and are throttled on purpose so combat feedback
  doesn't drain the battery.
