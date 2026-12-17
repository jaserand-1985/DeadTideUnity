using System.IO;
using DeadTide.Core;
using DeadTide.Editor;
using NUnit.Framework;
using UnityEngine;

namespace DeadTide.Tests
{
    public sealed class DeadTideEditorTests
    {
        [Test]
        public void AllTenCustomShadersExist()
        {
            string[] names = DeadTideBuildSetup.ShaderNames();
            Assert.AreEqual(10, names.Length);
            foreach (string shaderName in names)
            {
                Assert.IsNotNull(Shader.Find(shaderName), $"Shader '{shaderName}' should resolve in Unity.");
            }
        }

        [Test]
        public void CatalogContainsSixMapsAndThirteenBossesIncludingMagmaTitan()
        {
            Assert.AreEqual(6, GameCatalog.Maps.Length);
            Assert.AreEqual(13, GameCatalog.Bosses.Length);
            BossDef magmaTitan = GameCatalog.BossForLevel(13);
            Assert.AreEqual("MAGMA TITAN", magmaTitan.Name);
            Assert.IsTrue(magmaTitan.IsMoltenKaiju);
        }

        [Test]
        public void MenuDioramaStagesBridgeSpectacle()
        {
            var sim = new CombatSimulation();
            sim.EnterMenuPreview(new SaveData());
            Assert.AreEqual(GamePhase.Menu, sim.Phase);
            Assert.AreEqual(24, sim.Soldiers.Count);
            Assert.GreaterOrEqual(sim.Zombies.Count, 100);
            Assert.AreEqual(1, sim.Gates.Count);
            Assert.AreEqual(2, sim.Barrels.Count);
            Assert.IsNotNull(sim.Boss);
            sim.StepMenuShowcase(0.03f);
            Assert.Greater(sim.TimeElapsed, 0f);
        }

        [Test]
        public void GoreToggleAndExplosiveBarrelsRespectGoreOff()
        {
            var save = new SaveData { GoreEnabled = false, RunLevel = 1 };
            var sim = new CombatSimulation();
            sim.StartLevel(save, 1, GameMode.Run);
            Assert.GreaterOrEqual(sim.Barrels.Count, 2);
            sim.DetonateBarrel(sim.Barrels[0]);

            bool sawExplosion = false;
            bool sawGore = false;
            foreach (SimEvent ev in sim.Events)
            {
                if (ev.Type == SimEventType.BarrelExplode) sawExplosion = true;
                if (ev.Type == SimEventType.BloodSpray ||
                    ev.Type == SimEventType.BloodDecal ||
                    ev.Type == SimEventType.WoundMark ||
                    ev.Type == SimEventType.SeveredGib ||
                    ev.Type == SimEventType.RagdollBlast)
                {
                    sawGore = true;
                }
            }
            Assert.IsTrue(sawExplosion);
            Assert.IsFalse(sawGore, "Barrel blasts and combat must emit zero gore events while GoreEnabled is false.");
        }

        [Test]
        public void StreamingAssetsVatModelsDecodeCleanly()
        {
            string modelsDir = Path.Combine(Application.streamingAssetsPath, "Models");
            Assert.IsTrue(Directory.Exists(modelsDir), "StreamingAssets/Models directory must exist.");

            string[] required = { "soldier2", "vanguard", "wwzombie", "butcher", "mutagen" };
            foreach (string name in required)
            {
                DecodedVatModel decoded = VatModelParser.LoadFromDirectory(modelsDir, name, false);
                Assert.Greater(decoded.Meta.VertexCount, 100);
                Assert.Greater(decoded.Indices.Length, 100);
            }
        }
    }
}
