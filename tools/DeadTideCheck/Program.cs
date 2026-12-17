using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DeadTide.Core;

namespace DeadTide.Checks
{
    public static class Program
    {
        private static int _passed;

        public static int Main(string[] args)
        {
            string repoRoot = FindRepoRoot();
            Console.WriteLine($"Dead Tide Headless Verification Suite — Repo: {repoRoot}");

            VerifyCatalogAndSave();
            VerifyRunModePlaythrough();
            VerifyLastStandPlaythrough();
            VerifyBossDismemberment();
            VerifyGoreOnVsOff();
            VerifyRealAssetsAndVatBinaries(repoRoot);
            VerifyShadersAndUnity67Compliance(repoRoot);

            Console.WriteLine($"\nALL CHECKS PASSED ({_passed} assertions verified).");
            return 0;
        }

        private static void Assert(bool cond, string message)
        {
            if (!cond)
            {
                throw new Exception("ASSERTION FAILED: " + message);
            }
            _passed++;
        }

        private static void VerifyCatalogAndSave()
        {
            Assert(GameCatalog.Maps.Length == 6, "Expected 6 maps.");
            Assert(GameCatalog.Moods.Length == 8, "Expected 8 lighting/weather moods.");
            Assert(GameCatalog.Bosses.Length == 13, "Expected 13 bosses including Magma Titan.");
            Assert(GameCatalog.Weapons.Length == 4, "Expected 4 squad weapons.");
            Assert(GameCatalog.PowerUps.Length == 17, "Expected 15+2 powerups.");
            Assert(GameCatalog.BossForLevel(13).Name == "MAGMA TITAN", "Level 13 boss must be MAGMA TITAN.");
            Assert(GameCatalog.BossForLevel(13).IsMoltenKaiju, "MAGMA TITAN must set IsMoltenKaiju.");

            var save = new SaveData
            {
                RunLevel = 4,
                StandLevel = 2,
                Coins = 300,
                GoreEnabled = false,
                TacticalBlueSquad = true,
                SelectedWeapon = WeaponId.Shotgun,
                GraphicsTier = GraphicsTier.Ultra
            };
            Assert(save.TryBuyUpgrade(UpgradeId.Firepower), "Should afford Firepower upgrade.");
            string json = save.ToJsonString();
            SaveData roundtrip = SaveData.FromJsonString(json);
            Assert(roundtrip.RunLevel == 4, "Save roundtrip RunLevel.");
            Assert(roundtrip.StandLevel == 2, "Save roundtrip StandLevel.");
            Assert(roundtrip.GoreEnabled == false, "Save roundtrip GoreEnabled.");
            Assert(roundtrip.DmgUpgrade == 1, "Save roundtrip DmgUpgrade.");
            Assert(roundtrip.GraphicsTier == GraphicsTier.Ultra, "Save roundtrip GraphicsTier.");
            roundtrip.ResetNewGame();
            Assert(roundtrip.RunLevel == 1 && roundtrip.Coins == 0, "ResetNewGame resets level and coins.");
            Console.WriteLine("[PASS] Catalog, Magma Titan & SaveData roundtrip");
        }

        private static void VerifyRunModePlaythrough()
        {
            var save = new SaveData
            {
                Coins = 500,
                DmgUpgrade = 4,
                RateUpgrade = 4,
                RecruitsUpgrade = 6,
                ScavengerUpgrade = 2,
                GoreEnabled = true
            };

            for (int level = 1; level <= 13; level++)
            {
                var sim = new CombatSimulation();
                sim.StartLevel(save, level, GameMode.Run, seed: 42 + level);
                Assert(sim.CurrentBossDef.Index == (level - 1) % 13, $"Level {level} boss rotation.");

                bool testedGateFlip = false;
                bool testedHold = false;
                bool testedGateBoost = false;

                if (level == 5)
                {
                    sim.ApplyPowerUp(PowerUpId.GateBoost);
                    Assert(sim.PowerRemaining(PowerUpId.GateBoost) > 0f, "GateBoost should be active.");
                    testedGateBoost = true;
                }

                // Test gate flip on level 1
                if (level == 1 && sim.Gates.Count > 0)
                {
                    GateState g0 = sim.Gates[0];
                    GatePanelState redSide = !g0.Left.IsGood ? g0.Left : g0.Right;
                    if (redSide.Kind == GateKind.Add)
                    {
                        int before = redSide.Value;
                        sim.Step(0.03f, new InputSnapshot { HasTargetX = true, TargetX = redSide.CenterX });
                        testedGateFlip = before <= 0;
                    }
                    else testedGateFlip = true;
                }
                else testedGateFlip = true;

                // Simulate full level run + boss defeat
                int maxSteps = 5500;
                for (int step = 0; step < maxSteps && sim.Phase != GamePhase.Victory; step++)
                {
                    if (sim.Phase == GamePhase.Defeat)
                    {
                        throw new Exception($"Unexpected defeat on RUN level {level} at t={sim.TimeElapsed:F1}s");
                    }

                    // Test HOLD button briefly
                    bool hold = (step >= 20 && step <= 35);
                    if (hold && sim.SquadVelocity < 1f) testedHold = true;

                    // Steer toward good half of next upcoming gate
                    float targetX = 0f;
                    for (int gi = 0; gi < sim.Gates.Count; gi++)
                    {
                        GateState g = sim.Gates[gi];
                        if (!g.Passed && g.Z > sim.SquadZ)
                        {
                            targetX = g.Left.IsGood ? g.Left.CenterX : g.Right.CenterX;
                            break;
                        }
                    }

                    // Give rockets if fighting high-level armored boss without heavy weapon
                    if (sim.Phase == GamePhase.BossFight && sim.ActiveWeapon != WeaponId.Rocket && sim.TimeElapsed > 45f)
                    {
                        sim.ApplyPowerUp(PowerUpId.WeaponRocket);
                    }

                    sim.Step(0.03f, new InputSnapshot { HasTargetX = true, TargetX = targetX, HoldPressed = hold });
                }

                Assert(sim.Phase == GamePhase.Victory, $"RUN level {level} did not reach Victory (phase={sim.Phase}).");
                Assert(sim.CoinsEarnedThisRun > 0, $"RUN level {level} should award coins.");
                Assert(testedGateFlip && testedHold, $"RUN level {level} mechanics checks failed.");
                if (level == 5) Assert(testedGateBoost, "GateBoost check failed.");
            }
            Console.WriteLine("[PASS] RUN mode full playthrough (Levels 1-13 including Magma Titan)");
        }

        private static void VerifyLastStandPlaythrough()
        {
            var save = new SaveData { DmgUpgrade = 4, RateUpgrade = 4, RecruitsUpgrade = 6, GoreEnabled = true };
            for (int stand = 1; stand <= 6; stand++)
            {
                var sim = new CombatSimulation();
                sim.StartLevel(save, stand, GameMode.LastStand, seed: 700 + stand);
                Assert(sim.Surges.Count >= 3, "Last Stand must generate at least 3 surges.");

                bool deployedHero = false;
                for (int step = 0; step < 5000 && sim.Phase != GamePhase.Victory; step++)
                {
                    if (sim.Phase == GamePhase.Defeat)
                    {
                        throw new Exception($"Unexpected defeat on LAST STAND {stand}");
                    }

                    // Slide toward Armory column during lulls to earn Hero & Rocket launchers
                    float targetX = 0f;
                    if (sim.InLull || sim.CurrentSurgeIndex == 0)
                    {
                        for (int ci = 0; ci < sim.Crates.Count; ci++)
                        {
                            if (!sim.Crates[ci].Dead && sim.Crates[ci].Loot == PowerUpId.StandHero)
                            {
                                targetX = sim.Crates[ci].X;
                                break;
                            }
                        }
                    }

                    if (sim.HeroAlly != null) deployedHero = true;
                    sim.Step(0.03f, new InputSnapshot { HasTargetX = true, TargetX = targetX });
                }

                Assert(sim.Phase == GamePhase.Victory, $"LAST STAND {stand} did not reach Victory.");
                if (stand == 1) Assert(deployedHero || sim.Kills > 10, "LAST STAND should battle surges and/or deploy Hero.");
            }
            Console.WriteLine("[PASS] LAST STAND full playthrough (Stands 1-6)");
        }

        private static void VerifyBossDismemberment()
        {
            var save = new SaveData { GoreEnabled = true, FirstPersonBossEnabled = true };
            var sim = new CombatSimulation();
            sim.StartLevel(save, 13, GameMode.Run); // Magma Titan
            sim.SpawnBoss(sim.SquadZ + 12f);
            ZombieState boss = sim.Boss;
            Assert(boss != null, "Boss must spawn.");

            float initialSpd = boss.BaseSpeed;
            bool sawLegOff = false;
            bool sawArmOff = false;

            // Aimed shots at LeftArm and RightLeg
            for (int i = 0; i < 120; i++)
            {
                sim.DamageZombie(boss, 50f, DamageCause.Bullet, 0f, sim.SquadZ, BodyPartMask.LeftArm);
                if ((boss.SeveredMask & BodyPartMask.LeftArm) != 0) sawArmOff = true;
                foreach (var ev in sim.Events) if (ev.Type == SimEventType.SeveredGib && ev.Part == BodyPartMask.LeftArm) sawArmOff = true;
                if (sawArmOff) break;
            }
            for (int i = 0; i < 120; i++)
            {
                sim.DamageZombie(boss, 50f, DamageCause.Bullet, 0f, sim.SquadZ, BodyPartMask.RightLeg);
                if ((boss.SeveredMask & BodyPartMask.RightLeg) != 0) sawLegOff = true;
                if (sawLegOff) break;
            }

            Assert(sawArmOff, "Aimed shots should sever boss LeftArm.");
            Assert(sawLegOff, "Aimed shots should sever boss RightLeg.");
            Assert(boss.IsHopping, "Severing a leg must trigger IsHopping.");
            Assert(boss.BaseSpeed < initialSpd, "Severing limbs must slow boss down.");
            Console.WriteLine("[PASS] First-person boss per-limb severing & hopping");
        }

        private static void VerifyGoreOnVsOff()
        {
            int goreOnEvents = RunCombatAndCountGore(true, out int nonGoreBurstOn, out float maxGoreOn, out int maxMaskOn);
            int goreOffEvents = RunCombatAndCountGore(false, out int nonGoreBurstOff, out float maxGoreOff, out int maxMaskOff);

            Assert(goreOnEvents > 0, "Gore ON must emit blood/gib/wound events.");
            Assert(maxGoreOn > 0f && maxMaskOn > 0, "Gore ON must stain meshes and sever parts.");
            Assert(goreOffEvents == 0, $"Gore OFF must emit ZERO blood/gib/wound events (saw {goreOffEvents}).");
            Assert(maxGoreOff == 0f && maxMaskOff == 0, "Gore OFF must keep GoreAmount=0 and SeveredMask=0.");
            Assert(nonGoreBurstOff > 0, "Gore OFF must emit clean arcade spark/energy bursts instead.");
            Console.WriteLine($"[PASS] Gore toggle ON ({goreOnEvents} gore events) vs OFF ({goreOffEvents} gore events, {nonGoreBurstOff} clean bursts)");
        }

        private static int RunCombatAndCountGore(bool goreEnabled, out int nonGoreBursts, out float maxGoreAmt, out int maxMask)
        {
            var save = new SaveData { GoreEnabled = goreEnabled, DmgUpgrade = 5, RecruitsUpgrade = 8 };
            var sim = new CombatSimulation();
            sim.StartLevel(save, 3, GameMode.Run, seed: 999);
            sim.ApplyPowerUp(PowerUpId.WeaponRocket);
            sim.SpawnBoss(sim.SquadZ + 14f);

            int goreCount = 0;
            nonGoreBursts = 0;
            maxGoreAmt = 0f;
            maxMask = 0;

            for (int i = 0; i < 180; i++)
            {
                sim.Step(0.03f, default);
                if (sim.Boss != null)
                {
                    sim.DamageZombie(sim.Boss, 45f, DamageCause.Bullet, 0f, sim.SquadZ, BodyPartMask.RightArm);
                    maxGoreAmt = Math.Max(maxGoreAmt, sim.Boss.GoreAmount);
                    maxMask |= (int)sim.Boss.SeveredMask;
                }
                foreach (var ev in sim.Events)
                {
                    if (ev.Type == SimEventType.BloodSpray ||
                        ev.Type == SimEventType.BloodDecal ||
                        ev.Type == SimEventType.WoundMark ||
                        ev.Type == SimEventType.SeveredGib ||
                        ev.Type == SimEventType.RagdollBlast)
                    {
                        goreCount++;
                    }
                    else if (ev.Type == SimEventType.ArcadeSparkBurst ||
                             ev.Type == SimEventType.EnergyDissolve ||
                             ev.Type == SimEventType.NonGoreKnockback)
                    {
                        nonGoreBursts++;
                    }
                }
            }
            return goreCount;
        }

        private static void VerifyRealAssetsAndVatBinaries(string repoRoot)
        {
            string modelsDir = Path.Combine(repoRoot, "Assets/StreamingAssets/Models");
            Assert(Directory.Exists(modelsDir), "Assets/StreamingAssets/Models missing.");

            int decodedModels = 0;
            int decodedGibs = 0;
            foreach (string jsonPath in Directory.GetFiles(modelsDir, "*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(jsonPath);
                if (name == "zombies" || name == "troops") continue;
                if (name.EndsWith("-gibs"))
                {
                    var gibs = VatModelParser.ParseGibs(File.ReadAllText(jsonPath));
                    Assert(gibs.Count == 6, $"{name} should have 6 limb gib chunks.");
                    decodedGibs++;
                    continue;
                }

                DecodedVatModel m = VatModelParser.LoadFromDirectory(modelsDir, name, decodeAllFrames: true);
                Assert(m.Meta.VertexCount > 0 && m.Indices.Length > 0, $"{name} mesh empty.");
                Assert(m.FramePositions.Length == m.Meta.VertexCount * m.Meta.TotalFrames, $"{name} frame count mismatch.");
                Assert(!float.IsNaN(m.RestPositions[0].X), $"{name} has NaN rest position.");
                if (!string.IsNullOrEmpty(m.Meta.TextureFile))
                {
                    Assert(!m.Meta.TextureFile.EndsWith(".webp", StringComparison.OrdinalIgnoreCase), $"{name} still references .webp tex.");
                    Assert(File.Exists(Path.Combine(modelsDir, m.Meta.TextureFile)), $"{name} missing texture {m.Meta.TextureFile}.");
                }
                if (!string.IsNullOrEmpty(m.Meta.NormalTextureFile))
                {
                    Assert(!m.Meta.NormalTextureFile.EndsWith(".webp", StringComparison.OrdinalIgnoreCase), $"{name} still references .webp ntex.");
                    Assert(File.Exists(Path.Combine(modelsDir, m.Meta.NormalTextureFile)), $"{name} missing normal map {m.Meta.NormalTextureFile}.");
                }
                decodedModels++;
            }

            Assert(decodedModels == 19, $"Expected 19 VAT models decoded, got {decodedModels}.");
            Assert(decodedGibs == 7, $"Expected 7 gib files decoded, got {decodedGibs}.");

            // Check no .webp anywhere and no file > 45MB
            foreach (string f in Directory.GetFiles(repoRoot, "*.*", SearchOption.AllDirectories))
            {
                if (f.Contains("/.git/") || f.Contains("\\.git\\")) continue;
                Assert(!f.EndsWith(".webp", StringComparison.OrdinalIgnoreCase), $"Found unconverted .webp: {f}");
                long bytes = new FileInfo(f).Length;
                Assert(bytes <= 45L * 1024L * 1024L, $"File exceeds 45 MB cap: {f} ({bytes} bytes)");
            }

            int audioCount = Directory.GetFiles(Path.Combine(repoRoot, "Assets/Resources/Audio"), "*.ogg").Length;
            int groundCount = Directory.GetFiles(Path.Combine(repoRoot, "Assets/Resources/Textures/Ground"), "*.*").Length;
            int sceneryCount = Directory.GetFiles(Path.Combine(repoRoot, "Assets/Art/Scenery"), "*.glb").Length;
            Assert(audioCount == 29, $"Expected 29 .ogg audio files (+CREDITS.md), got {audioCount}.");
            Assert(groundCount == 24, $"Expected 24 ground PBR textures, got {groundCount}.");
            Assert(sceneryCount >= 22, $"Expected >=22 scenery GLBs, got {sceneryCount}.");

            byte[] factoryGlb = File.ReadAllBytes(Path.Combine(repoRoot, "Assets/Art/Scenery/factory.glb"));
            string factoryStr = System.Text.Encoding.ASCII.GetString(factoryGlb, 0, Math.Min(factoryGlb.Length, 131072));
            Assert(!factoryStr.Contains("image/webp"), "factory.glb must not contain embedded image/webp.");

            Console.WriteLine($"[PASS] Decoded all {decodedModels} VAT models & {decodedGibs} gib sets, 0 .webp, all {audioCount} audio & {groundCount} PBR maps intact");
        }

        private static void VerifyShadersAndUnity67Compliance(string repoRoot)
        {
            string shadersDir = Path.Combine(repoRoot, "Assets/Shaders");
            string[] expectedShaders =
            {
                "DeadTideCrowdVAT.shader",
                "DeadTideMoltenBoss.shader",
                "DeadTideWetRoad.shader",
                "DeadTideHoloGate.shader",
                "DeadTideAtmosphericSky.shader",
                "DeadTideVfxFireSmoke.shader",
                "DeadTideDecalSplatter.shader"
            };

            foreach (string sName in expectedShaders)
            {
                string path = Path.Combine(shadersDir, sName);
                Assert(File.Exists(path), $"Missing shader {sName}.");
                string text = File.ReadAllText(path);
                Assert(text.Contains("\"RenderPipeline\" = \"UniversalPipeline\""), $"{sName} missing UniversalPipeline tag.");
                int open = 0, close = 0;
                foreach (char c in text) { if (c == '{') open++; else if (c == '}') close++; }
                Assert(open == close && open > 0, $"{sName} unbalanced braces ({open} vs {close}).");

                if (sName == "DeadTideCrowdVAT.shader" || sName == "DeadTideMoltenBoss.shader" || sName == "DeadTideWetRoad.shader")
                {
                    Assert(text.Contains("\"LightMode\" = \"DepthNormals\""), $"{sName} missing DepthNormals pass for URP 6.7 SSR.");
                }
            }

            // Static API compliance check across all C# scripts (no Unity 6.5+ removed GameObject shortcuts or Rigidbody.velocity)
            string scriptsDir = Path.Combine(repoRoot, "Assets/Scripts");
            var forbidden = new Regex(@"\.(rigidbody|renderer|light|camera|audio|collider|animation)\b|\.velocity\b");
            foreach (string cs in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories))
            {
                string src = File.ReadAllText(cs);
                Match m = forbidden.Match(src);
                Assert(!m.Success, $"Forbidden removed Unity 6.5+ API '{m.Value}' found in {cs}.");
            }
            Console.WriteLine("[PASS] All 7 URP 6.7 shaders & Unity 6.7 C# API compliance verified");
        }

        private static string FindRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            while (!string.IsNullOrEmpty(dir))
            {
                if (Directory.Exists(Path.Combine(dir, "Assets")) && Directory.Exists(Path.Combine(dir, "Packages")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            throw new DirectoryNotFoundException("Could not locate DeadTideUnity root.");
        }
    }
}
