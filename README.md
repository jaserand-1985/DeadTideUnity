# Dead Tide — Unity 6.7 LTS Edition

A ground-up **Unity 6.7 LTS (`6000.7.0f1`) URP** rebuild and visual upgrade of **Dead Tide**, targeting **Windows PC** and **Android**, migrated from `jaserand-1985/Claude` (`claude/project-thread-du1f30`) into its own dedicated repository.

## Highlights & Upgrades

- **Unity 6.7 LTS Universal Render Pipeline (`17.7.0`):**
  - Dual-tier URP presets (`URP_PC_Ultra` & `URP_Android_High`) with Forward+ clustered lighting, HDR, AgX/ACES tonemapping, Dual/Kawase Bloom, Vignette, and Chromatic Aberration.
  - Custom HLSL URP shaders with `DepthNormals` passes for **Screen Space Reflections (SSR)** and **Ground Truth Ambient Occlusion (GTAO)** on wet roads, puddles, metallic armor, and glossy blood pools.
  - **Tile-Only Mode** enabled on Android mobile renderer assets for low-bandwidth Vulkan/GLES3 rendering.
- **Hybrid Visual Direction (Spectacle + Horror):**
  - **Highway Bridge** opens in crisp sunlit spectacle with towering glass skyscrapers, steel bridge trusses, and cobalt-blue tactical SWAT squad readability, then rotates dynamically through **Downtown**, **Pine Forest**, **Desert Highway**, **Dead Woods**, and **Factory District** across 8 atmospheric moods (`Sunlit Spectacle`, `Golden Hour`, `Dusk`, `Thick Fog`, `Nightfall`, `Mist`, `Dead of Night`, `Fog Bank`).
- **13 Bosses (including new Magma Titan Kaiju):**
  - All 12 original bosses (`Rotfather`, `Mother Maggot`, `The Butcher`, `The Warden`, `The Crawler`, `The Pumpkin King`, `The Flayed`, `Iron Grunt`, `The Axeman`, `Gutmouth`, `The Abomination`, `The Mutagen`) plus **Magma Titan** — a colossal volcanic kaiju with flowing HDR magma fissures (`DeadTideMoltenBoss.shader`), glowing dorsal spines, and rocket blast vulnerability.
- **Two Full Game Modes:**
  - **RUN Campaign:** Squad steering, shoot-to-flip holographic gates, Gate Boost, smart supply crates, roadside MEGA caches, HOLD button, brute halts, 4 weapons + squad leader minigun, 13 power-ups, and 4 Armory upgrades.
  - **LAST STAND:** Fixed defensive stand against escalating surges, Armory & Supply side columns, and deployable Hero ally (`2×` squad damage).
- **4 Camera Views & First-Person Boss Dismemberment:**
  - Smooth transitions between `DynamicLane`, `BossReveal`, `FirstPersonBoss` (aimed per-limb severing + one-legged hopping), and `SlowMoFinisher` (`Time.timeScale` dilation + Cinemachine impulse shake).
- **Strict Gore ON / OFF Toggle:**
  - **GORE ON:** Glossy spreading blood pools, blood sprays, per-hit bullet wounds, severed limbs/gibs with red interiors, and ragdoll blasts.
  - **GORE OFF:** Zero blood, wounds, or dismembered body parts — replaced with clean arcade spark bursts, energy dissolves, and knockback physics.

## Opening & Building in Unity 6.7 LTS

1. Open this folder in **Unity Hub** using **Unity `6000.7.0f1` (Unity 6.7 LTS)**.
2. Wait for package resolution (`Packages/manifest.json`) and script compilation.
3. From the top menu bar, run **`Dead Tide > Set up Project & Build`**.
   - Creates `Assets/Settings/URP_PC_Ultra.asset`, `Assets/Settings/URP_Android_High.asset`, and `Assets/Settings/DeadTide_PostProfile.asset`.
   - Creates `Assets/Scenes/DeadTide.unity` and sets it first in Build Settings.
   - Registers all 7 `DeadTide/*` shaders in `GraphicsSettings > Always Included Shaders`.
   - Configures Android (`Vulkan` + `IL2CPP` + `ARM64` + Min API 26) and Windows (`Direct3D12` + `Vulkan`).
4. Open `Assets/Scenes/DeadTide.unity` and press **Play** (or switch Build Profile to **Windows** / **Android** and build).

### Automated Visual Tour (`-shots`)

Launch a built player with `-shots <folder>` to automatically capture frames of the menu bridge, gameplay, boss reveal, and Gore-OFF mode:

```sh
DeadTide.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -shots ./Shots
```

## Controls

- **Steer / Aim:** Drag horizontally with mouse or touch, or use `A` / `D` / `Arrow Keys`.
- **HOLD:** Hold `Space` or press the on-screen **HOLD** button.
- **Pause:** `Esc` or top-right **II** button.
- **Screenshot:** `F12` saves to `Pictures/Dead Tide`.

## Headless Verification

Verify the pure-C# simulation, RUN/LAST STAND campaigns, boss dismemberment, Gore ON/OFF toggle, all 19 binary VAT models, audio/texture assets, and Unity 6.7 shader & API compliance without opening the Unity Editor:

```sh
dotnet run --project tools/DeadTideCheck
```
