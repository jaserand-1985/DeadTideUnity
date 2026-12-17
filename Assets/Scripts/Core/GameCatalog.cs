using System;
using System.Collections.Generic;

namespace DeadTide.Core
{
    public sealed class MapThemeDef
    {
        public MapThemeId Id;
        public string Key;
        public string Name;
        public string ShortName;
        public MoodId DefaultMood;
        public bool HasSkylineBackdrop;
        public bool HasBossArena;
        public string RoadTexture;
        public ColorRgb SkyTop;
        public ColorRgb SkyMid;
        public ColorRgb SkyHorizon;
        public ColorRgb SunColor;
        public float SunIntensity;
        public Vec3 SunDirection;
        public ColorRgb FogColor;
        public float FogNear;
        public float FogFar;
        public ColorRgb AmbientSky;
        public ColorRgb AmbientGround;
        public float Exposure;
        public float StormChance;
        public float Wetness;
    }

    public sealed class MoodDef
    {
        public MoodId Id;
        public string Name;
        public float Darkness;
        public float FogFactor;
        public float WetBoost;
    }

    public sealed class WeaponDef
    {
        public WeaponId Id;
        public string Key;
        public string Name;
        public int PartIndex;
        public float FireRateMultiplier;
        public int UnlockLevel;
    }

    public sealed class PowerUpDef
    {
        public PowerUpId Id;
        public string Key;
        public string Label;
        public string ShortLabel;
        public ColorRgb Color;
        public float Duration;
        public int UnlockLevel;
        public bool CanSpawnAsToken;
        public bool CanSpawnInCrate;
        public string Hint;
    }

    public sealed class BossDef
    {
        public int Index;
        public string Name;
        public string ModelName;
        public float SizeMultiplier;
        public float HpMultiplier;
        public float Speed;
        public float StompPower;
        public float BulletResist;
        public float FireResist;
        public float BlastResist;
        public bool IsMoltenKaiju;
        public bool HasMeleeWeapon;
        public string Tagline;

        public float ResistanceFor(DamageCause cause)
        {
            switch (cause)
            {
                case DamageCause.Bullet:
                case DamageCause.Turret:
                    return BulletResist;
                case DamageCause.Fire:
                    return FireResist;
                case DamageCause.Blast:
                    return BlastResist;
                default:
                    return 0f;
            }
        }
    }

    public enum UpgradeId
    {
        Firepower = 0,
        FireRate = 1,
        Recruits = 2,
        Scavenger = 3
    }

    public static class GameCatalog
    {
        public const float RoadWidth = 11.4f;
        public const float RoadHalfWidth = RoadWidth * 0.5f;
        public const float SteerClamp = 4.6f;
        public const float BulletSpeed = 44f;
        public const float WeaponRange = 36f;

        public static readonly MapThemeDef[] Maps =
        {
            new MapThemeDef
            {
                Id = MapThemeId.Bridge, Key = "bridge", Name = "HIGHWAY BRIDGE", ShortName = "BRIDGE",
                DefaultMood = MoodId.SunlitSpectacle, HasSkylineBackdrop = true, HasBossArena = false,
                RoadTexture = "road-asphalt",
                SkyTop = ColorRgb.FromHex("#1e4e94"), SkyMid = ColorRgb.FromHex("#5c9ee8"), SkyHorizon = ColorRgb.FromHex("#d6ebff"),
                SunColor = ColorRgb.FromHex("#fff2d6"), SunIntensity = 3.4f, SunDirection = new Vec3(-0.35f, 0.52f, 0.78f).Normalized,
                FogColor = ColorRgb.FromHex("#b9d8f4"), FogNear = 72f, FogFar = 440f,
                AmbientSky = ColorRgb.FromHex("#92c2ff"), AmbientGround = ColorRgb.FromHex("#455066"),
                Exposure = 1.15f, StormChance = 0.0f, Wetness = 0.15f
            },
            new MapThemeDef
            {
                Id = MapThemeId.Downtown, Key = "downtown", Name = "DOWNTOWN", ShortName = "DOWNTOWN",
                DefaultMood = MoodId.GoldenHour, HasSkylineBackdrop = true, HasBossArena = false,
                RoadTexture = "road-asphalt",
                SkyTop = ColorRgb.FromHex("#192642"), SkyMid = ColorRgb.FromHex("#6e5773"), SkyHorizon = ColorRgb.FromHex("#ff9e64"),
                SunColor = ColorRgb.FromHex("#ffb878"), SunIntensity = 2.6f, SunDirection = new Vec3(0.45f, 0.28f, 0.85f).Normalized,
                FogColor = ColorRgb.FromHex("#8c6c70"), FogNear = 36f, FogFar = 220f,
                AmbientSky = ColorRgb.FromHex("#b49cd2"), AmbientGround = ColorRgb.FromHex("#343038"),
                Exposure = 1.05f, StormChance = 0.03f, Wetness = 0.65f
            },
            new MapThemeDef
            {
                Id = MapThemeId.Forest, Key = "forest", Name = "PINE FOREST", ShortName = "FOREST",
                DefaultMood = MoodId.Mist, HasSkylineBackdrop = false, HasBossArena = false,
                RoadTexture = "road-dirt",
                SkyTop = ColorRgb.FromHex("#1c2b2e"), SkyMid = ColorRgb.FromHex("#4b6c63"), SkyHorizon = ColorRgb.FromHex("#a4bca8"),
                SunColor = ColorRgb.FromHex("#e3f0cb"), SunIntensity = 2.2f, SunDirection = new Vec3(-0.28f, 0.36f, 0.89f).Normalized,
                FogColor = ColorRgb.FromHex("#7c9684"), FogNear = 24f, FogFar = 140f,
                AmbientSky = ColorRgb.FromHex("#a7c7a9"), AmbientGround = ColorRgb.FromHex("#2c3424"),
                Exposure = 0.96f, StormChance = 0.02f, Wetness = 0.45f
            },
            new MapThemeDef
            {
                Id = MapThemeId.Desert, Key = "desert", Name = "DESERT HIGHWAY", ShortName = "DESERT",
                DefaultMood = MoodId.GoldenHour, HasSkylineBackdrop = false, HasBossArena = false,
                RoadTexture = "road-desert",
                SkyTop = ColorRgb.FromHex("#232542"), SkyMid = ColorRgb.FromHex("#9e5d4c"), SkyHorizon = ColorRgb.FromHex("#f2aa72"),
                SunColor = ColorRgb.FromHex("#ffb070"), SunIntensity = 2.9f, SunDirection = new Vec3(0.35f, 0.25f, 0.9f).Normalized,
                FogColor = ColorRgb.FromHex("#a67658"), FogNear = 42f, FogFar = 230f,
                AmbientSky = ColorRgb.FromHex("#e5c2a8"), AmbientGround = ColorRgb.FromHex("#523a28"),
                Exposure = 1.0f, StormChance = 0.0f, Wetness = 0.0f
            },
            new MapThemeDef
            {
                Id = MapThemeId.DeadWoods, Key = "deadwoods", Name = "DEAD WOODS", ShortName = "WOODS",
                DefaultMood = MoodId.DeadOfNight, HasSkylineBackdrop = false, HasBossArena = false,
                RoadTexture = "road-dirt",
                SkyTop = ColorRgb.FromHex("#0a0a16"), SkyMid = ColorRgb.FromHex("#2b1c36"), SkyHorizon = ColorRgb.FromHex("#823438"),
                SunColor = ColorRgb.FromHex("#a8bcff"), SunIntensity = 1.35f, SunDirection = new Vec3(0.15f, 0.34f, 0.93f).Normalized,
                FogColor = ColorRgb.FromHex("#2f2438"), FogNear = 16f, FogFar = 105f,
                AmbientSky = ColorRgb.FromHex("#7c729e"), AmbientGround = ColorRgb.FromHex("#191418"),
                Exposure = 0.85f, StormChance = 0.06f, Wetness = 0.5f
            },
            new MapThemeDef
            {
                Id = MapThemeId.FactoryDistrict, Key = "industrial", Name = "FACTORY DISTRICT", ShortName = "FACTORY",
                DefaultMood = MoodId.Dusk, HasSkylineBackdrop = true, HasBossArena = true,
                RoadTexture = "road-asphalt",
                SkyTop = ColorRgb.FromHex("#16120e"), SkyMid = ColorRgb.FromHex("#3e3026"), SkyHorizon = ColorRgb.FromHex("#8f603a"),
                SunColor = ColorRgb.FromHex("#ffc68e"), SunIntensity = 2.0f, SunDirection = new Vec3(-0.5f, 0.24f, 0.83f).Normalized,
                FogColor = ColorRgb.FromHex("#4b3e34"), FogNear = 22f, FogFar = 135f,
                AmbientSky = ColorRgb.FromHex("#c9ae92"), AmbientGround = ColorRgb.FromHex("#2a231d"),
                Exposure = 0.92f, StormChance = 0.04f, Wetness = 0.75f
            }
        };

        public static readonly MoodDef[] Moods =
        {
            new MoodDef { Id = MoodId.SunlitSpectacle, Name = "SUNLIT SPECTACLE", Darkness = 0.00f, FogFactor = 0.05f, WetBoost = 0.00f },
            new MoodDef { Id = MoodId.GoldenHour,      Name = "GOLDEN HOUR",      Darkness = 0.08f, FogFactor = 0.14f, WetBoost = 0.10f },
            new MoodDef { Id = MoodId.Dusk,            Name = "DUSK",             Darkness = 0.18f, FogFactor = 0.25f, WetBoost = 0.15f },
            new MoodDef { Id = MoodId.ThickFog,        Name = "THICK FOG",        Darkness = 0.28f, FogFactor = 0.85f, WetBoost = 0.35f },
            new MoodDef { Id = MoodId.Nightfall,       Name = "NIGHTFALL",        Darkness = 0.65f, FogFactor = 0.30f, WetBoost = 0.25f },
            new MoodDef { Id = MoodId.Mist,            Name = "MIST",             Darkness = 0.35f, FogFactor = 0.55f, WetBoost = 0.30f },
            new MoodDef { Id = MoodId.DeadOfNight,     Name = "DEAD OF NIGHT",    Darkness = 0.88f, FogFactor = 0.60f, WetBoost = 0.50f },
            new MoodDef { Id = MoodId.FogBank,         Name = "FOG BANK",         Darkness = 0.50f, FogFactor = 1.00f, WetBoost = 0.60f }
        };

        public static readonly WeaponDef[] Weapons =
        {
            new WeaponDef { Id = WeaponId.Rifle,   Key = "rifle",   Name = "RIFLE",   PartIndex = 1, FireRateMultiplier = 1.00f, UnlockLevel = 1 },
            new WeaponDef { Id = WeaponId.Shotgun, Key = "shotgun", Name = "SHOTGUN", PartIndex = 4, FireRateMultiplier = 0.42f, UnlockLevel = 2 },
            new WeaponDef { Id = WeaponId.Rocket,  Key = "rocket",  Name = "ROCKETS", PartIndex = 3, FireRateMultiplier = 0.20f, UnlockLevel = 3 },
            new WeaponDef { Id = WeaponId.Flamer,  Key = "flamer",  Name = "FLAMER",  PartIndex = 5, FireRateMultiplier = 3.00f, UnlockLevel = 4 }
        };

        public static readonly PowerUpDef[] PowerUps =
        {
            new PowerUpDef { Id = PowerUpId.RapidFire,      Key = "rapid",     Label = "RAPID FIRE",       ShortLabel = "RAPID",     Color = ColorRgb.FromHex("#ff9a2e"), Duration = 8f,  UnlockLevel = 1, CanSpawnAsToken = true,  CanSpawnInCrate = true,  Hint = "FIRE RATE x2.4" },
            new PowerUpDef { Id = PowerUpId.SpreadShot,     Key = "spread",    Label = "SPREAD SHOT",      ShortLabel = "SPREAD",    Color = ColorRgb.FromHex("#ffd23f"), Duration = 8f,  UnlockLevel = 1, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "THREE BULLETS PER SHOT" },
            new PowerUpDef { Id = PowerUpId.Shield,         Key = "shield",    Label = "SHIELD",           ShortLabel = "SHIELD",    Color = ColorRgb.FromHex("#4fc3ff"), Duration = 7f,  UnlockLevel = 1, CanSpawnAsToken = true,  CanSpawnInCrate = true,  Hint = "ZOMBIES DIE ON CONTACT" },
            new PowerUpDef { Id = PowerUpId.Freeze,         Key = "freeze",    Label = "FREEZE",           ShortLabel = "FREEZE",    Color = ColorRgb.FromHex("#a9ecff"), Duration = 6f,  UnlockLevel = 3, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "THE HORDE SLOWS TO A CRAWL" },
            new PowerUpDef { Id = PowerUpId.Airstrike,      Key = "strike",    Label = "AIRSTRIKE",        ShortLabel = "AIRSTRIKE", Color = ColorRgb.FromHex("#c49bff"), Duration = 0f,  UnlockLevel = 2, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "BOMBS SWEEP THE ROAD AHEAD" },
            new PowerUpDef { Id = PowerUpId.Reinforcements, Key = "recruit",   Label = "REINFORCEMENTS",   ShortLabel = "+ MEN",     Color = ColorRgb.FromHex("#5ee07a"), Duration = 0f,  UnlockLevel = 1, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "FRESH SOLDIERS JOIN THE SQUAD" },
            new PowerUpDef { Id = PowerUpId.HollowPoints,   Key = "power",     Label = "HOLLOW POINTS",    ShortLabel = "DMG x2",    Color = ColorRgb.FromHex("#ff4d4d"), Duration = 7f,  UnlockLevel = 2, CanSpawnAsToken = true,  CanSpawnInCrate = true,  Hint = "DOUBLE DAMAGE" },
            new PowerUpDef { Id = PowerUpId.Adrenaline,     Key = "sprint",    Label = "ADRENALINE",       ShortLabel = "SPRINT",    Color = ColorRgb.FromHex("#f4f1e8"), Duration = 5f,  UnlockLevel = 3, CanSpawnAsToken = true,  CanSpawnInCrate = false, Hint = "CHARGE FASTER, STEER QUICKER" },
            new PowerUpDef { Id = PowerUpId.SalvageMagnet,  Key = "magnet",    Label = "SALVAGE MAGNET",   ShortLabel = "MAGNET",    Color = ColorRgb.FromHex("#ff6fb1"), Duration = 6f,  UnlockLevel = 4, CanSpawnAsToken = true,  CanSpawnInCrate = false, Hint = "CRATES AHEAD BREAK OPEN BY THEMSELVES" },
            new PowerUpDef { Id = PowerUpId.GateBoost,      Key = "double",    Label = "GATE BOOST",       ShortLabel = "GATE x2",   Color = ColorRgb.FromHex("#ffc531"), Duration = 15f, UnlockLevel = 5, CanSpawnAsToken = true,  CanSpawnInCrate = false, Hint = "YOUR NEXT BLUE GATE COUNTS TWICE" },
            new PowerUpDef { Id = PowerUpId.SentryGun,      Key = "turret",    Label = "SENTRY GUN",       ShortLabel = "SENTRY",    Color = ColorRgb.FromHex("#9dff6a"), Duration = 9f,  UnlockLevel = 6, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "AN AUTO-TURRET FIGHTS BESIDE YOU" },
            new PowerUpDef { Id = PowerUpId.MegaCache,      Key = "mega",      Label = "MEGA CACHE",       ShortLabel = "MEGA",      Color = ColorRgb.FromHex("#ffc531"), Duration = 0f,  UnlockLevel = 2, CanSpawnAsToken = false, CanSpawnInCrate = false, Hint = "ROCKETS, HOLLOW POINTS, RAPID FIRE AND BACKUP" },
            new PowerUpDef { Id = PowerUpId.WeaponShotgun,  Key = "w_shotgun", Label = "SHOTGUNS",         ShortLabel = "SHOTGUN",   Color = ColorRgb.FromHex("#ffb15a"), Duration = 0f,  UnlockLevel = 1, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "CLOSE-RANGE PELLET BLASTS" },
            new PowerUpDef { Id = PowerUpId.WeaponRocket,   Key = "w_rocket",  Label = "ROCKET LAUNCHERS", ShortLabel = "ROCKETS",   Color = ColorRgb.FromHex("#ff5a3d"), Duration = 20f, UnlockLevel = 1, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "ROCKETS FOR 20 SECONDS" },
            new PowerUpDef { Id = PowerUpId.WeaponFlamer,   Key = "w_flamer",  Label = "FLAMETHROWERS",    ShortLabel = "FLAMER",    Color = ColorRgb.FromHex("#ff8a1f"), Duration = 0f,  UnlockLevel = 2, CanSpawnAsToken = false, CanSpawnInCrate = true,  Hint = "BURN THE HORDE TO ASH" },
            new PowerUpDef { Id = PowerUpId.StandPlus,      Key = "plus",      Label = "REINFORCEMENTS",   ShortLabel = "+",         Color = ColorRgb.FromHex("#4fa8ff"), Duration = 0f,  UnlockLevel = 99, CanSpawnAsToken = false, CanSpawnInCrate = false, Hint = "SQUAD REINFORCEMENTS" },
            new PowerUpDef { Id = PowerUpId.StandHero,      Key = "hero",      Label = "HERO",             ShortLabel = "HERO",      Color = ColorRgb.FromHex("#ffcc33"), Duration = 0f,  UnlockLevel = 99, CanSpawnAsToken = false, CanSpawnInCrate = false, Hint = "A HERO FIGHTS BESIDE YOU: DOUBLE DAMAGE" }
        };

        public static readonly BossDef[] Bosses =
        {
            new BossDef { Index = 0,  Name = "ROTFATHER",       ModelName = "mutant",      SizeMultiplier = 1.00f, HpMultiplier = 1.00f, Speed = 1.25f, StompPower = 1.00f, Tagline = "ALPHA MUTANT" },
            new BossDef { Index = 1,  Name = "MOTHER MAGGOT",   ModelName = "zombiegirl",  SizeMultiplier = 0.78f, HpMultiplier = 0.75f, Speed = 2.30f, StompPower = 0.70f, Tagline = "SMALL BUT FAST" },
            new BossDef { Index = 2,  Name = "THE BUTCHER",     ModelName = "butcher",     SizeMultiplier = 0.95f, HpMultiplier = 0.85f, Speed = 1.80f, StompPower = 0.90f, HasMeleeWeapon = true, Tagline = "FAST, CARRIES A BLADE" },
            new BossDef { Index = 3,  Name = "THE WARDEN",      ModelName = "prisoner",    SizeMultiplier = 0.90f, HpMultiplier = 0.95f, Speed = 1.80f, StompPower = 0.90f, BulletResist = 0.20f, Tagline = "FAST, TOUGH SKIN" },
            new BossDef { Index = 4,  Name = "THE CRAWLER",     ModelName = "crawler",     SizeMultiplier = 0.85f, HpMultiplier = 0.90f, Speed = 2.20f, StompPower = 0.90f, FireResist = -0.30f, Tagline = "CRAWLS FAST, HATES FIRE" },
            new BossDef { Index = 5,  Name = "THE PUMPKIN KING",ModelName = "pumpkinhulk", SizeMultiplier = 1.20f, HpMultiplier = 1.30f, Speed = 1.10f, StompPower = 1.20f, FireResist = 0.60f, Tagline = "FIREPROOF" },
            new BossDef { Index = 6,  Name = "THE FLAYED",      ModelName = "skinless",    SizeMultiplier = 1.05f, HpMultiplier = 1.10f, Speed = 1.50f, StompPower = 1.10f, FireResist = -0.30f, HasMeleeWeapon = true, Tagline = "CLEAVER, NO SKIN: BURNS EASILY" },
            new BossDef { Index = 7,  Name = "IRON GRUNT",      ModelName = "wwzombie",    SizeMultiplier = 1.10f, HpMultiplier = 1.15f, Speed = 1.30f, StompPower = 1.00f, BulletResist = 0.40f, FireResist = 0.20f, BlastResist = -0.30f, Tagline = "ARMORED: ROCKETS HIT HARD" },
            new BossDef { Index = 8,  Name = "THE AXEMAN",      ModelName = "ghoul",       SizeMultiplier = 1.10f, HpMultiplier = 1.15f, Speed = 1.40f, StompPower = 1.15f, BulletResist = 0.15f, HasMeleeWeapon = true, Tagline = "SWINGS A FIRE AXE" },
            new BossDef { Index = 9,  Name = "GUTMOUTH",        ModelName = "ch10",        SizeMultiplier = 1.30f, HpMultiplier = 1.45f, Speed = 0.95f, StompPower = 1.30f, BulletResist = 0.15f, Tagline = "HUGE" },
            new BossDef { Index = 10, Name = "THE ABOMINATION", ModelName = "abomination", SizeMultiplier = 1.35f, HpMultiplier = 1.35f, Speed = 0.90f, StompPower = 1.35f, BulletResist = 0.15f, Tagline = "HUGE, THICK HIDE" },
            new BossDef { Index = 11, Name = "THE MUTAGEN",     ModelName = "mutagen",     SizeMultiplier = 1.25f, HpMultiplier = 1.40f, Speed = 1.10f, StompPower = 1.35f, BulletResist = 0.10f, BlastResist = -0.20f, Tagline = "GIANT CLAW: ROCKETS HIT HARD" },
            new BossDef { Index = 12, Name = "MAGMA TITAN",     ModelName = "magmatitan",  SizeMultiplier = 1.55f, HpMultiplier = 1.60f, Speed = 0.92f, StompPower = 1.45f, BulletResist = 0.22f, FireResist = 0.80f, BlastResist = -0.35f, IsMoltenKaiju = true, Tagline = "MOLTEN KAIJU: HIT WITH ROCKETS" }
        };

        public static readonly string[] WalkerModels = { "wwzombie", "prisoner", "zombiegirl", "ch10" };
        public static readonly string[] BruteModels = { "pumpkinhulk", "mutant", "punk", "clerk", "lurker" };

        public static MapThemeDef GetMap(MapThemeId id) => Maps[(int)id];
        public static MapThemeDef ThemeForLevel(int level, string selectedMap)
        {
            if (!string.IsNullOrEmpty(selectedMap) && selectedMap != "auto")
            {
                for (int i = 0; i < Maps.Length; i++)
                {
                    if (Maps[i].Key == selectedMap) return Maps[i];
                }
            }
            return Maps[(Math.Max(1, level) - 1) % Maps.Length];
        }

        public static MoodDef MoodForLevel(int level, MapThemeDef map)
        {
            int l = Math.Max(1, level);
            int cycle = (l - 1) / Maps.Length;
            if (cycle == 0)
            {
                return Moods[(int)map.DefaultMood];
            }
            MoodDef baseMood = Moods[(l - 1 + cycle) % Moods.Length];
            float ramp = l > 1 ? Math.Clamp(0.10f + (l - 2) * 0.02f, 0f, 0.30f) : 0f;
            return new MoodDef
            {
                Id = baseMood.Id,
                Name = baseMood.Name,
                Darkness = Math.Clamp(baseMood.Darkness + ramp, 0f, 0.95f),
                FogFactor = Math.Clamp(baseMood.FogFactor + ramp * 0.5f, 0f, 1f),
                WetBoost = baseMood.WetBoost
            };
        }

        public static BossDef BossForLevel(int level) => Bosses[(Math.Max(1, level) - 1) % Bosses.Length];
        public static WeaponDef GetWeapon(WeaponId id) => Weapons[(int)id];
        public static PowerUpDef GetPowerUp(PowerUpId id) => PowerUps[(int)id];

        public static int UpgradeCost(UpgradeId id, int currentRank)
        {
            int baseCost = id == UpgradeId.Firepower ? 45 :
                           id == UpgradeId.FireRate ? 45 :
                           id == UpgradeId.Recruits ? 60 : 50;
            return (int)Math.Round(baseCost * Math.Pow(1.55, Math.Max(0, currentRank)));
        }

        public static List<PowerUpId> UnlockedPowers(int level, bool forCrate)
        {
            var list = new List<PowerUpId>();
            for (int i = 0; i < PowerUps.Length; i++)
            {
                PowerUpDef p = PowerUps[i];
                if (p.UnlockLevel <= level && (forCrate ? p.CanSpawnInCrate : p.CanSpawnAsToken))
                {
                    list.Add(p.Id);
                }
            }
            return list;
        }
    }
}
