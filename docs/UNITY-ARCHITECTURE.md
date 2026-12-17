# Dead Tide Unity 6.7 Architecture

## 1. Layer Separation (`DeadTide.Core` vs `DeadTide.Unity`)

| Assembly | Folder | Unity Dependency | Purpose |
| --- | --- | --- | --- |
| `DeadTide.Core` | `Assets/Scripts/Core/` | None (`noEngineReferences: true`) | Deterministic gameplay (`CombatSimulation`), `GameCatalog`, `SaveData`, and binary `VatModelParser`. Shared 1:1 with `tools/DeadTideCheck`. |
| `DeadTide.Runtime` | `Assets/Scripts/Unity/` | URP 17.7, Cinemachine 6.7, Input System 6.7, glTFast 6.22 | Instanced GPU VAT rendering, Magma Titan procedural boss, 6 worlds, holographic gates, PhysX debris/gibs, audio pooling, and HUD. |
| `DeadTide.Editor` | `Assets/Scripts/Editor/` | UnityEditor | One-click `DeadTideBuildSetup` (URP presets, scene, shader inclusion, PC/Android PlayerSettings) and `DeadTideBuildCheck`. |
| `DeadTide.EditorTests` | `Assets/Tests/Editor/` | NUnit | EditMode tests verifying shaders, catalog, Gore OFF safety, and real VAT decoding. |

## 2. Custom Unity 6.7 URP Shaders (`Assets/Shaders/`)

- **`DeadTide/CrowdVAT`**: Dual-clip VAT frame blending on GPU (`_VatPosTex` RGBAHalf + `_VatNormTex` RGBA32), tactical blue uniform tinting, per-instance gun attachment masking, Gore-gated limb severing bitmask, procedural 3D blood spread, hit flash/char/freeze tint, sky rim light, `ShadowCaster`, and `DepthNormals` pass for URP 6.7 SSR.
- **`DeadTide/MoltenBoss`**: Multi-octave ridged noise magma fissures + glowing dorsal spine masks for **Magma Titan** (`HDR` emission compatible with AgX + Bloom).
- **`DeadTide/WetRoad`**: World-space PBR asphalt/dirt/sand (`Albedo`, `Normal`, `ORM`), procedural puddle mask with low roughness, animated concentric rain ripples, and `DepthNormals` smoothness output for SSR puddle reflections.
- **`DeadTide/HoloGate`**: Translucent energy gate with Fresnel edges, scanlines, bullet-impact ripple pulse, flip progress bar, and gold shimmer for `GateBoost`.
- **`DeadTide/AtmosphericSky`**: Procedural 3-stop sky dome with sun disc/halo, scrolling clouds, and storm lightning flash.
- **`DeadTide/VfxFireSmoke`**: Cooling blackbody fireball + six-way-inspired directional smoke shading.
- **`DeadTide/DecalSplatter`**: Glossy spreading blood pools with specular highlight vs matte rocket scorch craters.

## 3. Asset Pipeline & Coordinate Conversion

All original assets from `jaserand-1985/Claude` (`claude/project-thread-du1f30`) were migrated into Unity-native formats:
- **Textures**: All `.webp` files in `Ground/`, `Scenery/tex/`, `Models/`, and embedded inside `factory.glb` were converted to `.png` (normals/ORM/alpha) or `.jpg` Q=92 (4K boss diffuse textures) so Unity imports every asset natively without WebP plugins, keeping every file well below GitHub's 45 MB limit.
- **Handedness**: `VatModelParser` mirrors Three.js right-handed coordinates (`+Y up, -Z forward`) into Unity left-handed (`+Y up, +Z forward`) by negating `Z` on positions/normals and flipping triangle winding `(i1 <-> i2)`.
