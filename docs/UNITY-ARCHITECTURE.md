# Dead Tide Unity 6.7 Architecture

## 1. Layer Separation (`DeadTide.Core` vs `DeadTide.Unity`)

| Assembly | Folder | Unity Dependency | Purpose |
| --- | --- | --- | --- |
| `DeadTide.Core` | `Assets/Scripts/Core/` | None (`noEngineReferences: true`) | Deterministic gameplay (`CombatSimulation`), `GameCatalog`, `SaveData`, explosive `BarrelState` chain logic, massive mob caps (`240` soldiers / `750` zombies), live menu diorama, and binary `VatModelParser`. Shared 1:1 with `tools/DeadTideCheck`. |
| `DeadTide.Runtime` | `Assets/Scripts/Unity/` | URP 17.7, Cinemachine 6.7, Input System 6.7, glTFast 6.22, uGUI 2.0 | `DeadTideAssetCatalog`, GPU-instanced VAT crowds & sculpted `MagmaTitan` boss + vortex, 6 real-GLB worlds with catenary bridge cables, outlined world-space gates/crates/barrels, GPU-instanced tracers/muzzles & shockwave rings, tracked squad badge + floating popups. |
| `DeadTide.Editor` | `Assets/Scripts/Editor/` | UnityEditor | One-click `DeadTideBuildSetup` (catalog population, URP presets, scene, 10-shader inclusion, PC/Android PlayerSettings) and `DeadTideBuildCheck`. |
| `DeadTide.EditorTests` | `Assets/Tests/Editor/` | NUnit | EditMode tests verifying all 10 shaders, catalog, Bridge menu diorama, barrel Gore-OFF safety, and real VAT decoding. |

## 2. Custom Unity 6.7 URP Shaders (`Assets/Shaders/`)

- **`DeadTide/CrowdVAT`**: Dual-clip VAT frame blending on GPU (`_VatPosTex` RGBAHalf + `_VatNormTex` RGBA32), tactical blue uniform tinting, per-instance gun attachment masking, Gore-gated limb severing bitmask, procedural 3D blood spread, hit flash/char/freeze tint, sky rim light, `ShadowCaster`, and `DepthNormals` pass.
- **`DeadTide/MoltenBoss`**: Multi-octave ridged noise magma fissures + glowing HDR dorsal spine masks for `MagmaTitan.glb`.
- **`DeadTide/MagmaVortex`**: Additive spiraling HDR eruption plasma column & lava ring surrounding Magma Titan.
- **`DeadTide/WetRoad`**: World-space PBR ground, anti-aliased double-yellow centerlines, dashed white lane stripes, shoulder stripes, tire wear, procedural puddle masks, rain ripples, and `DepthNormals` smoothness output for SSR reflections.
- **`DeadTide/SkyscraperFacade`**: Curtain-wall mullions, reflective sky-glass Fresnel panels, and randomized lit windows + `DepthNormals` pass.
- **`DeadTide/OceanWater`**: Layered animated ocean wave normals, deep-to-shallow gradient, Fresnel sky bounce, and sun glints.
- **`DeadTide/HoloGate`**: Translucent energy gate with plasma frame, subtle holo grid, rising chevrons, bullet-impact radial ripple, flip bar, and gold shimmer for `GateBoost`.
- **`DeadTide/AtmosphericSky`**: Procedural 3-stop sky dome with sun disc/halo, scrolling clouds, and storm lightning flash.
- **`DeadTide/VfxFireSmoke`**: Cooling blackbody fireball + six-way-inspired directional smoke shading.
- **`DeadTide/DecalSplatter`**: Glossy spreading blood pools vs matte scorch craters.

## 3. 3D Asset Pipeline & Generation (`tools/asset-pipeline/`)

- **Migrated Scenery & VAT Crowds (`jaserand-1985/Claude` `du1f30`):** 19 VAT models, 7 gib sets, 29 `.ogg` audio files, 24 ground PBR `.png` textures, and 27 scenery `.glb` files (zero `.webp`).
- **Procedural High-Detail GLB Generator (`generate_spectacle_assets.py`):** Generates **16** self-contained glTF 2.0 `.glb` files (`MagmaTitan.glb` with 9 articulated hierarchy nodes, 5 weapon meshes from `guns.json`, `ExplosiveBarrel`, `SupplyCrate`, `MegaCache` with embedded PNG textures, `BridgeTower`, `BridgeTrussSegment`, `JerseyBarrier`, `WreckedCar`, `Gravestone`, `IronFence`, `SandstoneMesa`).
- **Handedness:** `VatModelParser` mirrors Three.js right-handed coordinates (`+Y up, -Z forward`) into Unity left-handed (`+Y up, +Z forward`) by negating `Z` on positions/normals and flipping triangle winding `(i1 <-> i2)`.
