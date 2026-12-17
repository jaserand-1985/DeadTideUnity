# Free 3D & VFX Asset Upgrades (Zero-Cost Drop-In Guide)

**Yes — adding curated Unity Asset Store and CC0 3D/VFX packs is 100% free.**
While Dead Tide already ships out of the box with **27 migrated scenery `.glb` models**, **16 newly sculpted boss/prop/weapon `.glb` models**, **19 binary VAT animated characters/bosses**, and **10 custom Unity 6.7 URP shaders**, you can swap in even higher-detail AAA environment meshes or VFX prefabs in seconds without writing any C# code.

---

## Best 100% Free Unity Asset Store & CC0 Packs

### Official Unity Asset Store (Free — Add to Account & Import via Package Manager)
1. **Unity Particle Pack** *(Unity Technologies — Free)*
   - High-resolution fireballs, muzzle sparks, smoke plumes, hit impacts, and volumetric explosion spritesheets compatible with URP.
2. **Universal RP 3D Sample Scenes** *(Unity Technologies — Free)*
   - Ready-made URP materials, decal shaders, volumetric lighting props, and industrial architecture meshes.
3. **Terrain Sample Asset Pack** *(Unity Technologies — Free)*
   - Crisp photorealistic PBR textures for road shoulders, forest soil, cliffs, and desert rocks.
4. **FREE Stylized PBR Textures / Yughues Free Concrete & Metal Materials** *(Unity Asset Store — Free)*
   - Additional tileable concrete, asphalt, rusted metal, and brick textures for Downtown and Factory buildings.

### Open-License CC0 Model Libraries (Commercial-Friendly, Zero Royalties)
1. **Quaternius — Ultimate Monsters / Zombies / Post-Apocalyptic / Nature / Modular City** *(CC0)*
   - Dead Tide already uses Quaternius CC0 foundations; any additional `.glb`/`.fbx` vehicles, ruined towers, or monster bosses drop straight into Unity.
2. **Kenney — City Kit (Suburban / Commercial / Roads), Graveyard Kit, Space/Weapons** *(CC0)*
   - Clean modular skyscrapers, highway overpasses, street furniture, and crisp stylized buildings.
3. **Poly Pizza & Sketchfab CC0 Filter** *(CC0)*
   - Free standalone `.glb` props (bridges, helicopters, tankers, kaiju monsters, wrecked cars).

---

## 3-Step Zero-Code Swap in Unity

Because all world builders, gates, crates, barrels, weapons, and Magma Titan read from a single ScriptableObject catalog, you never need to touch scripts:

1. Run **`Dead Tide > Set up Project & Build`** once in Unity `6000.7.0f1` so `Assets/Resources/DeadTideAssetCatalog.asset` is populated.
2. Click **`Assets/Resources/DeadTideAssetCatalog.asset`** in the Unity Project window.
3. Drag any imported free prefab from the Asset Store (`.prefab`, `.fbx`, or `.glb`) directly onto the matching slot in the Inspector:
   - **Bosses & Props:** `MagmaTitanPrefab`, `ExplosiveBarrel`, `SupplyCrate`, `MegaCache`
   - **Architecture & Street:** `BridgeTower`, `BridgeTrussSegment`, `JerseyBarrier`, `WreckedCar`, `Gravestone`, `IronFence`, `SandstoneMesa`, `BuildingMedium`, `BuildingSmall`, `FactoryComplex`, `Streetlight`, `TrafficLight`
   - **Weapons:** `WeaponRifle`, `WeaponMinigun`, `WeaponRocket`, `WeaponShotgun`, `WeaponFlamer`

> **Tip:** `WorldBuilder` automatically normalizes imported scenery scale and places every prefab flush on ground `Y` while stripping conflicting colliders, so third-party prefabs fit the bridge and lane geometry cleanly right away.
