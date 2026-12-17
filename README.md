# Dead Tide — Unity 6.7 LTS Edition

A ground-up **Unity 6.7 LTS (`6000.7.0f1`) URP** rebuild and full visual spectacle overhaul of **Dead Tide**, targeting **Windows PC** and **Android**, migrated from `jaserand-1985/Claude` into its own dedicated repository.

## Visual & Gameplay Overhaul Highlights

- **Unity 6.7 LTS Universal Render Pipeline (`17.7.0`) & 10 Custom HLSL Shaders:**
  - Dual-tier URP presets (`URP_PC_Ultra` & `URP_Android_High` with Mobile Tile-Only Mode), Forward+ clustered lighting, HDR, AgX/ACES tonemapping, Bloom, Vignette, and Chromatic Aberration.
  - **`DeadTide/WetRoad`**: World-space PBR asphalt/dirt/sand with crisp double-yellow centerlines, dashed white lane markings, tire wear bands, puddles, rain ripples, and `DepthNormals` smoothness for SSR reflections.
  - **`DeadTide/SkyscraperFacade`**: World-space sunlit glass curtain walls, structural mullions, sky Fresnel reflections, and lit interior office windows flanking Highway Bridge & Downtown.
  - **`DeadTide/OceanWater`**: Animated scrolling ocean waves below Highway Bridge with Fresnel sky bounce and sun-glint highlights.
  - **`DeadTide/MoltenBoss` & `DeadTide/MagmaVortex`**: Articulated volcanic **Magma Titan** kaiju (`Assets/Art/Bosses/MagmaTitan.glb`) standing inside a swirling HDR plasma eruption column with blazing ridged magma fissures and crystal dorsal spines.
  - **`DeadTide/HoloGate`**, **`DeadTide/CrowdVAT`**, **`DeadTide/AtmosphericSky`**, **`DeadTide/VfxFireSmoke`**, and **`DeadTide/DecalSplatter`**.
- **True 3D Worlds & Props (`43` Prefabs Wired via `DeadTideAssetCatalog`):**
  - Instantiates all **27** migrated `.glb` scenery models (`Pine_1/2`, `CommonTree_1/2`, `Birch_1`, `DeadTree_1/2`, `TwistedTree_1`, `Building_Medium_2_001`, `Building_Small_1`, `factory`, `factory_hall`, containers, streetlights, traffic lights, rocks, ferns, bushes) PLUS **16** newly sculpted `.glb` models (`MagmaTitan`, 5 spinning 3D weapon pickups, `ExplosiveBarrel`, `SupplyCrate`, `MegaCache`, `BridgeTower` + catenary suspension cables, `BridgeTrussSegment`, `JerseyBarrier`, `WreckedCar`, `Gravestone`, `IronFence`, `SandstoneMesa`).
- **Massive Mob Scale & Explosive Chain Reactions:**
  - GPU-instanced VAT crowd capacity scaled to **240 tactical blue SWAT soldiers** and **750 surging zombies** across a widened `11.4m` highway.
  - Shoot **Explosive Red TNT Barrels** inside hordes to trigger blazing multi-barrel chain detonations, expanding ground shockwave rings, camera punch, and `KILL COMBO` streaks.
  - GPU-instanced bullet tracers & muzzle flashes, crisp black-outlined world-space gate/barrel labels, tracked cobalt-blue squad count pill badge (`x24`, `x148`), and pooled rising combat text (`+24`, `BOOM!`, `50x MASSACRE!`).
- **Live Sunlit Bridge Title Diorama & Strict Gore Toggle:**
  - Launches directly onto a live animated Highway Bridge battle (`24` blue soldiers, `+24 / -18` gate, TNT barrels, `130`-zombie horde, and towering Magma Titan) beneath a clean lower-deck menu.
  - **GORE ON:** Glossy blood pools, sprays, bullet wounds, severed limbs/gibs with red interiors, ragdoll blasts.
  - **GORE OFF:** Zero blood, wounds, or severed body parts — replaced with clean arcade spark bursts, energy dissolves, and knockback physics.

## Opening & Building in Unity 6.7 LTS

1. Open this folder in **Unity Hub** using **Unity `6000.7.0f1` (Unity 6.7 LTS)**.
2. Wait for package resolution (`Packages/manifest.json`) and initial `.glb` import (`glTFast 6.22.0`).
3. From the top menu bar, run **`Dead Tide > Set up Project & Build`** (or **`Dead Tide > Rebuild Asset Catalog & Scene`** to regenerate assets & scene):
   - Populates `Assets/Resources/DeadTideAssetCatalog.asset` with all 43 `.glb` prefabs.
   - Creates `Assets/Settings/URP_PC_Ultra.asset`, `Assets/Settings/URP_Android_High.asset`, and `Assets/Settings/DeadTide_PostProfile.asset`.
   - Creates `Assets/Scenes/DeadTide.unity` and sets it first in Build Settings.
   - Registers all 10 `DeadTide/*` shaders in `GraphicsSettings > Always Included Shaders`.
   - Configures ground PBR texture importers, Input System (`Both`), Android (`Vulkan` + `IL2CPP` + `ARM64` + Min API 26), and Windows (`Direct3D12` + `Vulkan`).
4. Open `Assets/Scenes/DeadTide.unity` and press **Play**, or use **`Dead Tide > Build Windows x64 Player`** / **`Dead Tide > Build Android APK (ARM64 Vulkan)`** to export builds cleanly.

Want to drop in free Asset Store packs? See [docs/FREE-ASSET-UPGRADES.md](docs/FREE-ASSET-UPGRADES.md).

## Controls & Headless Verification

- **Steer / Aim:** Drag horizontally with mouse or touch, or use `A` / `D` / `Arrow Keys`.
- **HOLD:** Hold `Space` or press on-screen **HOLD**.
- **Pause / Screenshot:** `Esc` (pause) · `F12` (`Pictures/Dead Tide`).

```sh
dotnet run --project tools/DeadTideCheck
```
