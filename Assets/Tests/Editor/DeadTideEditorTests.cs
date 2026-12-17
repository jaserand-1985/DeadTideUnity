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
        public void AllCustomShadersExist()
        {
            foreach (string shaderName in DeadTideBuildSetup.ShaderNames())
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
        public void GoreToggleSuppressesBloodAndGibEvents()
        {
            var save = new SaveData { GoreEnabled = false, RunLevel = 1 };
            var sim = new CombatSimulation();
            sim.StartLevel(save, 1, GameMode.Run);
            sim.SpawnBoss(sim.SquadZ + 12f);

            bool sawGore = false;
            for (int step = 0; step < 240; step++)
            {
                sim.Step(0.03f, default);
                foreach (SimEvent ev in sim.Events)
                {
                    if (ev.Type == SimEventType.BloodSpray ||
                        ev.Type == SimEventType.BloodDecal ||
                        ev.Type == SimEventType.WoundMark ||
                        ev.Type == SimEventType.SeveredGib ||
                        ev.Type == SimEventType.RagdollBlast)
                    {
                        sawGore = true;
                    }
                }
            }
            Assert.IsFalse(sawGore, "No blood or gib events may emit while GoreEnabled is false.");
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
