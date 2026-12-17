using System;
using System.Collections.Generic;

namespace DeadTide.Core
{
    public sealed class SoldierState
    {
        public int Id;
        public bool IsLeader;
        public float OffsetX;
        public float OffsetZ;
        public float TargetOffsetX;
        public float TargetOffsetZ;
        public float Cooldown;
        public float AnimPhase;
        public float PopScale;
        public ColorRgb UniformColor;
    }

    public sealed class ZombieState
    {
        public int Id;
        public ZombieKind Kind;
        public string ModelName = "";
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public float Scale;
        public float Hp;
        public float MaxHp;
        public float BaseSpeed;
        public float AnimPhase;
        public float FlashTimer;
        public float HitTimer;
        public float Knockback;
        public float BurnTimer;
        public float CharAmount;
        public float GoreAmount;
        public BodyPartMask SeveredMask;
        public int BitesRemaining;
        public bool IsDying;
        public float DyingTimer;
        public bool IsAttacking;
        public float FlyVx;
        public float FlyVy;
        public float FlyVz;
        public float FlySpin;
        public bool IsFlying;
        public float SlideTimer;
        public float SlideX;
        public float SlideZ;
        public ColorRgb TintColor;
        public int GroupId;
        public float GroupOffsetX;
        public float GroupBaseX;
        public bool IsTideWalker;

        // Boss-specific state
        public BossDef BossDef;
        public float RoarTimer;
        public bool HasFinishedOpeningRoar;
        public bool Enraged;
        public float ChargeTimer;
        public float LungeTimer;
        public bool IsHopping;
        public int[] LimbHp = new int[6]; // 0=Torso,1=Head,2=LeftArm,3=RightArm,4=LeftLeg,5=RightLeg
        public int[] LimbMaxHp = new int[6];
    }

    public sealed class GatePanelState
    {
        public GateKind Kind;
        public int Value;
        public float CenterX;
        public float HitsAccumulated;
        public float Progress;
        public bool Boosted;
        public float FlashTimer;

        public bool IsGood => Kind == GateKind.Multiply || (Kind == GateKind.Add && Value > 0);
        public string DisplayText =>
            Kind == GateKind.Add ? (Value > 0 ? $"+{Value}" : Value < 0 ? $"-{Math.Abs(Value)}" : "0") :
            Kind == GateKind.Multiply ? $"x{Value}" : $"/{Value}";
    }

    public sealed class GateState
    {
        public int Id;
        public float Z;
        public GatePanelState Left = new GatePanelState();
        public GatePanelState Right = new GatePanelState();
        public float HitsPerValue;
        public bool Passed;
        public float Fade = 1f;
    }

    public sealed class CrateState
    {
        public int Id;
        public float X;
        public float Y;
        public float Z;
        public float Size = 1.25f;
        public PowerUpId Loot;
        public float Hp;
        public float MaxHp;
        public bool IsMega;
        public bool IsSmartResolved;
        public bool IsBlockColumnItem;
        public int ColumnSide; // -1 left, +1 right
        public int BlockBonusAmount;
        public float FlashTimer;
        public float RiseProgress = 1f;
        public bool Dead;
    }

    public sealed class TokenState
    {
        public int Id;
        public float X;
        public float Z;
        public PowerUpId Power;
        public float Phase;
        public bool Dead;
    }

    public sealed class ProjectileState
    {
        public int Id;
        public bool IsRocket;
        public bool IsHeroShot;
        public float X;
        public float Y;
        public float Z;
        public float Vx;
        public float Vz;
        public float Speed;
        public float Life;
        public float Damage;
        public float Wobble;
        public float TrailTimer;
        public bool Dead;
    }

    public sealed class HeroAllyState
    {
        public int Side;
        public bool Jumping;
        public bool Down;
        public float JumpT;
        public float StartX;
        public float StartY;
        public float StartZ;
        public float X;
        public float Y;
        public float Z;
        public int Hp;
        public int MaxHp;
        public float Cooldown;
        public float AimYaw;
        public float FlashTimer;
    }

    public sealed class HordeTrigger
    {
        public float TriggerZ;
        public bool Spawned;
    }

    public sealed class StandSurgeDef
    {
        public int WalkerCount;
        public int BruteCount;
        public float Duration;
        public int RemainingWalkers;
        public int RemainingBrutes;
        public float Elapsed;
    }

    public sealed class BarrelState
    {
        public int Id;
        public float X;
        public float Z;
        public float Hp;
        public float MaxHp;
        public float Radius = 0.68f;
        public float FlashTimer;
        public bool Dead;
        public float DetonateDelay = -1f;
    }

    public sealed class CombatSimulation
    {
        public const int MaxSoldiers = 240;
        public const int MaxZombies = 750;
        public const int MaxBullets = 1200;
        public const float StandSquadZ = 180f;

        private static readonly ColorRgb[] SoldierColors =
        {
            ColorRgb.FromHex("#2468e8"),
            ColorRgb.FromHex("#2c74f5"),
            ColorRgb.FromHex("#1e5ad0"),
            ColorRgb.FromHex("#347eff")
        };

        private static readonly ColorRgb[] ClassicColors =
        {
            ColorRgb.FromHex("#6f7d45"),
            ColorRgb.FromHex("#7d7a50"),
            ColorRgb.FromHex("#66753f"),
            ColorRgb.FromHex("#5d6a3c")
        };

        private static readonly ColorRgb[] ShirtTints =
        {
            ColorRgb.FromHex("#5b4b5e"), ColorRgb.FromHex("#4d5a6b"),
            ColorRgb.FromHex("#7a5a3d"), ColorRgb.FromHex("#6b3a34"),
            ColorRgb.FromHex("#43544a"), ColorRgb.FromHex("#8a7f6a"),
            ColorRgb.FromHex("#2f3a4f"), ColorRgb.FromHex("#6a6f78")
        };

        private Random _rng = new Random(1985);
        private int _nextId = 1;

        public SaveData Save { get; private set; } = new SaveData();
        public int Level { get; private set; } = 1;
        public GameMode Mode { get; private set; } = GameMode.Run;
        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        public MapThemeDef CurrentMap { get; private set; } = GameCatalog.Maps[0];
        public MoodDef CurrentMood { get; private set; } = GameCatalog.Moods[0];
        public BossDef CurrentBossDef { get; private set; } = GameCatalog.Bosses[0];
        public CameraViewMode CameraMode { get; private set; } = CameraViewMode.DynamicLane;

        public float TimeElapsed { get; private set; }
        public float LevelLength { get; private set; } = 260f;
        public float SquadX { get; private set; }
        public float TargetX { get; private set; }
        public float SquadZ { get; private set; }
        public float SquadRadius { get; private set; } = 1f;
        public float SquadSpeed { get; private set; } = 5.4f;
        public float SquadVelocity { get; private set; } = 5.4f;
        public bool IsHolding { get; private set; }
        public bool IsBruteHalt { get; private set; }
        public WeaponId ActiveWeapon { get; private set; } = WeaponId.Rifle;
        public int Kills { get; private set; }
        public int CoinsEarnedThisRun { get; private set; }
        public int SoldiersLostThisRun { get; private set; }
        public int KillCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public int PeakSquadCount { get; private set; }
        public int PeakLiveZombies { get; private set; }
        public float IntroTimer { get; private set; }
        public float FinisherTimer { get; private set; }
        public float StompCooldown { get; private set; }
        public float TurretTimer { get; private set; }
        public float TurretCooldown { get; private set; }
        public float AimYaw { get; private set; }
        public float AimPitch { get; private set; }

        public readonly Dictionary<PowerUpId, float> ActivePowers = new Dictionary<PowerUpId, float>();
        public readonly List<SoldierState> Soldiers = new List<SoldierState>();
        public readonly List<ZombieState> Zombies = new List<ZombieState>();
        public readonly List<GateState> Gates = new List<GateState>();
        public readonly List<CrateState> Crates = new List<CrateState>();
        public readonly List<BarrelState> Barrels = new List<BarrelState>();
        public readonly List<TokenState> Tokens = new List<TokenState>();
        public readonly List<ProjectileState> Projectiles = new List<ProjectileState>();
        public readonly List<HordeTrigger> Hordes = new List<HordeTrigger>();
        public readonly List<StandSurgeDef> Surges = new List<StandSurgeDef>();
        public readonly List<SimEvent> Events = new List<SimEvent>();

        public HeroAllyState HeroAlly { get; private set; }
        public int CurrentSurgeIndex { get; private set; } = -1;
        public float SurgeSpawnAccum { get; private set; }
        public float LullTimer { get; private set; }
        public bool InLull { get; private set; }
        public int TotalStandZombiesRemaining { get; private set; }

        private int _armoryCounter;
        private int _supplyCounter;
        private int _shotCounter;
        private int _fireRoundRobin;
        private float _airstrikeTimer;
        private float _airstrikeNextZ;
        private float _magnetCooldown;

        public ZombieState Boss
        {
            get
            {
                for (int i = 0; i < Zombies.Count; i++)
                {
                    if (Zombies[i].Kind == ZombieKind.Boss) return Zombies[i];
                }
                return null;
            }
        }

        public float ProgressNormalized
        {
            get
            {
                if (Mode == GameMode.LastStand)
                {
                    if (Phase == GamePhase.BossFight || Phase == GamePhase.BossIntro || Phase == GamePhase.Victory) return 1f;
                    if (Surges.Count == 0) return 0f;
                    return Math.Clamp((CurrentSurgeIndex + 1f) / Surges.Count, 0f, 1f);
                }
                return Math.Clamp(SquadZ / Math.Max(1f, LevelLength), 0f, 1f);
            }
        }

        public void EnterMenuPreview(SaveData save)
        {
            StartLevel(save, save != null ? save.ActiveLevel : 1, GameMode.Run);
            Phase = GamePhase.Menu;
            if (Save.SelectedMap == "auto")
            {
                CurrentMap = GameCatalog.Maps[0];
                CurrentMood = GameCatalog.Moods[(int)CurrentMap.DefaultMood];
            }

            // Stage iconic sunlit bridge diorama (matching reference spectacle)
            Soldiers.Clear();
            Zombies.Clear();
            Gates.Clear();
            Crates.Clear();
            Barrels.Clear();
            Tokens.Clear();
            Projectiles.Clear();
            Hordes.Clear();
            Events.Clear();

            SquadX = 0f;
            TargetX = 0f;
            SquadZ = 18f;
            SquadVelocity = SquadSpeed;
            ActiveWeapon = WeaponId.Rifle;

            for (int i = 0; i < 24; i++) AddSoldier(true);
            LayoutSquad(true);

            var g = new GateState
            {
                Id = _nextId++,
                Z = 34f,
                Left = new GatePanelState { Kind = GateKind.Add, Value = 24, CenterX = -GameCatalog.RoadHalfWidth * 0.5f },
                Right = new GatePanelState { Kind = GateKind.Add, Value = -18, CenterX = GameCatalog.RoadHalfWidth * 0.5f },
                HitsPerValue = 2f
            };
            Gates.Add(g);

            Barrels.Add(new BarrelState { Id = _nextId++, X = -2.2f, Z = 42f, Hp = 8f, MaxHp = 8f });
            Barrels.Add(new BarrelState { Id = _nextId++, X = 2.4f, Z = 43.5f, Hp = 8f, MaxHp = 8f });

            Crates.Add(new CrateState
            {
                Id = _nextId++,
                X = 3.2f,
                Y = 0.65f,
                Z = 39f,
                Size = 1.35f,
                Loot = PowerUpId.WeaponRocket,
                Hp = 12f,
                MaxHp = 12f,
                IsSmartResolved = true
            });

            // Towering Magma Titan + 130-zombie horde surging across the bridge
            BossDef titan = GameCatalog.Bosses[12];
            Zombies.Add(new ZombieState
            {
                Id = _nextId++,
                Kind = ZombieKind.Boss,
                ModelName = titan.ModelName,
                X = -2.2f,
                Y = 0f,
                Z = 56f,
                Scale = 4.9f,
                Hp = 5000f,
                MaxHp = 5000f,
                BaseSpeed = 0f,
                BossDef = titan,
                Enraged = false,
                HasFinishedOpeningRoar = true,
                TintColor = ColorRgb.FromHex("#ff5a1f")
            });

            for (int i = 0; i < 130; i++)
            {
                float zx = Rand(-GameCatalog.RoadHalfWidth + 0.65f, GameCatalog.RoadHalfWidth - 0.65f);
                float zz = Rand(46f, 68f);
                bool brute = i % 26 == 13;
                Zombies.Add(new ZombieState
                {
                    Id = _nextId++,
                    Kind = brute ? ZombieKind.Brute : ZombieKind.Walker,
                    ModelName = brute
                        ? GameCatalog.BruteModels[i % GameCatalog.BruteModels.Length]
                        : GameCatalog.WalkerModels[i % GameCatalog.WalkerModels.Length],
                    X = zx,
                    Y = 0f,
                    Z = zz,
                    Scale = brute ? 1.75f : Rand(0.94f, 1.08f),
                    Hp = 10f,
                    MaxHp = 10f,
                    BaseSpeed = 1.6f,
                    AnimPhase = Rand(0f, 6.28f),
                    BitesRemaining = brute ? 3 : 1,
                    TintColor = brute ? ColorRgb.FromHex("#3b2f45") : ShirtTints[i % ShirtTints.Length]
                });
            }

            PeakSquadCount = Soldiers.Count;
            PeakLiveZombies = Zombies.Count;
        }

        public void StepMenuShowcase(float dt)
        {
            if (Phase != GamePhase.Menu) return;
            dt = Math.Clamp(dt, 0f, 0.05f);
            TimeElapsed += dt;
            for (int i = 0; i < Soldiers.Count; i++)
            {
                Soldiers[i].AnimPhase += dt * 9.5f;
                Soldiers[i].PopScale = Math.Min(1f, Soldiers[i].PopScale + dt * 4f);
            }
            for (int i = 0; i < Zombies.Count; i++)
            {
                Zombies[i].AnimPhase += dt * 5.2f;
            }
            for (int i = 0; i < Tokens.Count; i++)
            {
                Tokens[i].Phase += dt;
            }
        }

        public void StartLevel(SaveData save, int level, GameMode mode, int seed = 1985)
        {
            Save = save ?? new SaveData();
            Level = Math.Max(1, level);
            Mode = mode;
            _rng = new Random(seed ^ (Level * 7919) ^ ((int)Mode * 31));
            _nextId = 1;

            CurrentMap = GameCatalog.ThemeForLevel(Level, Save.SelectedMap);
            CurrentMood = GameCatalog.MoodForLevel(Level, CurrentMap);
            CurrentBossDef = GameCatalog.BossForLevel(Level);

            Phase = GamePhase.Run;
            CameraMode = CameraViewMode.DynamicLane;
            TimeElapsed = 0f;
            LevelLength = Math.Min(560f, 230f + Level * 26f);
            SquadX = 0f;
            TargetX = 0f;
            SquadZ = Mode == GameMode.LastStand ? StandSquadZ : 0f;
            SquadSpeed = 5.4f;
            SquadVelocity = Mode == GameMode.LastStand ? 0f : SquadSpeed;
            IsHolding = false;
            IsBruteHalt = false;
            ActiveWeapon = Mode == GameMode.LastStand
                ? WeaponId.Rifle
                : (Save.SelectedWeapon != WeaponId.Rocket && Level >= GameCatalog.GetWeapon(Save.SelectedWeapon).UnlockLevel
                    ? Save.SelectedWeapon
                    : WeaponId.Rifle);

            Kills = 0;
            CoinsEarnedThisRun = 0;
            SoldiersLostThisRun = 0;
            KillCombo = 0;
            ComboTimer = 0f;
            IntroTimer = 0f;
            FinisherTimer = 0f;
            StompCooldown = 0.8f;
            TurretTimer = 0f;
            TurretCooldown = 0f;
            AimYaw = 0f;
            AimPitch = 0f;
            HeroAlly = null;
            CurrentSurgeIndex = -1;
            SurgeSpawnAccum = 0f;
            LullTimer = 1.2f;
            InLull = true;
            _armoryCounter = 0;
            _supplyCounter = 0;
            _shotCounter = 0;
            _fireRoundRobin = 0;
            _airstrikeTimer = 0f;

            ActivePowers.Clear();
            Soldiers.Clear();
            Zombies.Clear();
            Gates.Clear();
            Crates.Clear();
            Barrels.Clear();
            Tokens.Clear();
            Projectiles.Clear();
            Hordes.Clear();
            Surges.Clear();
            Events.Clear();

            int fails = Math.Min(3, Save.GetFails(Level, Mode));
            int backup = fails * (2 + (Level + 1) / 2);
            int startCount = Save.StartingSoldiers + backup + (Mode == GameMode.LastStand ? 4 + Level : 0);
            for (int i = 0; i < startCount; i++) AddSoldier(true);
            LayoutSquad(true);
            PeakSquadCount = Soldiers.Count;
            PeakLiveZombies = 0;

            if (Mode == GameMode.LastStand)
            {
                GenerateLastStand();
            }
            else
            {
                GenerateRunCourse();
            }

            Emit(SimEventType.BannerNotice, new Vec3(SquadX, 0f, SquadZ), CurrentMap.Name,
                $"{CurrentMood.Name} · BOSS: {CurrentBossDef.Name}", GameCatalog.GetPowerUp(PowerUpId.GateBoost).Color);
        }

        public float PowerRemaining(PowerUpId id) => ActivePowers.TryGetValue(id, out float t) ? Math.Max(0f, t) : 0f;

        public void Step(float dt, InputSnapshot input)
        {
            Events.Clear();
            if (Phase == GamePhase.Menu || Phase == GamePhase.Victory || Phase == GamePhase.Defeat) return;
            dt = Math.Clamp(dt, 0f, 0.05f);
            TimeElapsed += dt;

            if (ComboTimer > 0f)
            {
                ComboTimer = Math.Max(0f, ComboTimer - dt);
                if (ComboTimer == 0f) KillCombo = 0;
            }

            // Update active power timers
            UpdatePowers(dt);

            if (FinisherTimer > 0f)
            {
                FinisherTimer = Math.Max(0f, FinisherTimer - dt);
                if (FinisherTimer == 0f)
                {
                    CompleteVictory();
                    return;
                }
            }

            if (Phase == GamePhase.BossIntro)
            {
                IntroTimer -= dt;
                CameraMode = CameraViewMode.BossReveal;
                if (IntroTimer <= 0f)
                {
                    Phase = GamePhase.BossFight;
                    CameraMode = Save.FirstPersonBossEnabled ? CameraViewMode.FirstPersonBoss : CameraViewMode.DynamicLane;
                }
                UpdateZombies(dt);
                return;
            }

            // Steering
            float steerSpeed = PowerRemaining(PowerUpId.Adrenaline) > 0f ? 13.5f : 9.6f;
            if (input.HasTargetX)
            {
                TargetX = Math.Clamp(input.TargetX, -GameCatalog.SteerClamp, GameCatalog.SteerClamp);
                SquadX += (TargetX - SquadX) * Math.Min(1f, dt * 11f);
            }
            else if (Math.Abs(input.SteerAxis) > 0.01f)
            {
                TargetX = Math.Clamp(SquadX + input.SteerAxis * steerSpeed * dt, -GameCatalog.SteerClamp, GameCatalog.SteerClamp);
                SquadX = TargetX;
            }

            AimYaw = Math.Clamp(AimYaw + input.AimYawOffset, -0.55f, 0.55f);
            AimPitch = Math.Clamp(AimPitch + input.AimPitchOffset, -0.25f, 0.35f);

            // Movement & phase advancement
            if (Mode == GameMode.Run)
            {
                StepRunMovement(dt, input.HoldPressed);
            }
            else
            {
                StepLastStandTide(dt);
            }

            UpdateSquadFormation(dt);
            FireSquadWeapons(dt);
            if (HeroAlly != null) UpdateHeroAlly(dt);
            if (PowerRemaining(PowerUpId.SentryGun) > 0f) UpdateSentryTurret(dt);
            if (PowerRemaining(PowerUpId.SalvageMagnet) > 0f) UpdateSalvageMagnet(dt);
            if (_airstrikeTimer > 0f) UpdateAirstrike(dt);

            UpdateProjectiles(dt);
            UpdateGates(dt);
            UpdateTokens(dt);
            UpdateCrates(dt);
            UpdateBarrels(dt);
            UpdateZombies(dt);

            if (Soldiers.Count > PeakSquadCount) PeakSquadCount = Soldiers.Count;
            int liveZ = 0;
            for (int i = 0; i < Zombies.Count; i++) if (!Zombies[i].IsDying) liveZ++;
            if (liveZ > PeakLiveZombies) PeakLiveZombies = liveZ;

            if (Soldiers.Count <= 0 && Phase != GamePhase.Defeat)
            {
                Phase = GamePhase.Defeat;
                Save.RecordFail(Level, Mode);
                Emit(SimEventType.BannerNotice, new Vec3(SquadX, 0f, SquadZ), "SQUAD WIPED OUT",
                    "TRY AGAIN WITH REINFORCEMENTS", ColorRgb.FromHex("#ff4d4d"));
                Emit(SimEventType.AudioCue, new Vec3(SquadX, 0f, SquadZ), "defeat", "", ColorRgb.FromHex("#ffffff"));
            }
        }

        private void StepRunMovement(float dt, bool holdPressed)
        {
            if (Phase == GamePhase.Run)
            {
                IsHolding = holdPressed;
                IsBruteHalt = false;
                for (int i = 0; i < Zombies.Count; i++)
                {
                    ZombieState z = Zombies[i];
                    if (!z.IsDying && z.Kind == ZombieKind.Brute && z.Z - SquadZ < 7.5f && z.Z > SquadZ - 1f)
                    {
                        IsBruteHalt = true;
                        break;
                    }
                }

                float desiredSpeed = (IsHolding || IsBruteHalt) ? 0f : SquadSpeed * (PowerRemaining(PowerUpId.Adrenaline) > 0f ? 1.6f : 1f);
                SquadVelocity += (desiredSpeed - SquadVelocity) * Math.Min(1f, dt * 8f);
                SquadZ += SquadVelocity * dt;

                // Spawn upcoming hordes
                for (int i = 0; i < Hordes.Count; i++)
                {
                    HordeTrigger h = Hordes[i];
                    if (!h.Spawned && SquadZ >= h.TriggerZ - 42f)
                    {
                        h.Spawned = true;
                        SpawnHordeAt(h.TriggerZ, i);
                    }
                }

                if (SquadZ >= LevelLength)
                {
                    SquadZ = LevelLength;
                    SquadVelocity = 0f;
                    SpawnBoss(LevelLength + 28f);
                }
            }
            else if (Phase == GamePhase.BossFight)
            {
                SquadVelocity = 0f;
                CameraMode = Save.FirstPersonBossEnabled ? CameraViewMode.FirstPersonBoss : CameraViewMode.DynamicLane;
            }
        }

        private void StepLastStandTide(float dt)
        {
            SquadVelocity = 0f;
            if (Phase == GamePhase.Run)
            {
                if (InLull)
                {
                    LullTimer -= dt;
                    if (LullTimer <= 0f)
                    {
                        InLull = false;
                        CurrentSurgeIndex++;
                        if (CurrentSurgeIndex < Surges.Count)
                        {
                            StandSurgeDef s = Surges[CurrentSurgeIndex];
                            s.RemainingWalkers = s.WalkerCount;
                            s.RemainingBrutes = s.BruteCount;
                            s.Elapsed = 0f;
                            SpawnBarrelsForSurge();
                            Emit(SimEventType.BannerNotice, new Vec3(SquadX, 0f, SquadZ),
                                $"SURGE {CurrentSurgeIndex + 1}",
                                CurrentSurgeIndex == Surges.Count - 1 ? "FINAL SURGE!" : $"{Surges.Count - CurrentSurgeIndex - 1} MORE AFTER THIS",
                                ColorRgb.FromHex("#ff6a5a"));
                        }
                        else
                        {
                            SpawnBoss(SquadZ + 34f);
                        }
                    }
                }
                else if (CurrentSurgeIndex >= 0 && CurrentSurgeIndex < Surges.Count)
                {
                    StandSurgeDef s = Surges[CurrentSurgeIndex];
                    s.Elapsed += dt;
                    SurgeSpawnAccum += dt;
                    float spawnInterval = Math.Max(0.05f, s.Duration / Math.Max(1, s.WalkerCount));
                    while (SurgeSpawnAccum >= spawnInterval && (s.RemainingWalkers > 0 || s.RemainingBrutes > 0))
                    {
                        SurgeSpawnAccum -= spawnInterval;
                        if (s.RemainingWalkers > 0)
                        {
                            s.RemainingWalkers--;
                            SpawnZombie(Rand(-GameCatalog.RoadHalfWidth + 0.7f, GameCatalog.RoadHalfWidth - 0.7f),
                                SquadZ + 36f + Rand(0f, 5f), ZombieKind.Walker, 0, 0f, 0f, true);
                        }
                        if (s.RemainingBrutes > 0 && s.Elapsed > s.Duration * 0.45f)
                        {
                            s.RemainingBrutes--;
                            SpawnZombie(Rand(-3.2f, 3.2f), SquadZ + 38f, ZombieKind.Brute, 0, 0f, 0f, true);
                        }
                    }

                    int alive = 0;
                    for (int i = 0; i < Zombies.Count; i++)
                    {
                        if (!Zombies[i].IsDying && Zombies[i].Kind != ZombieKind.Boss) alive++;
                    }
                    TotalStandZombiesRemaining = alive + s.RemainingWalkers + s.RemainingBrutes;

                    if (s.RemainingWalkers == 0 && s.RemainingBrutes == 0 && (alive <= Math.Max(5, s.WalkerCount / 6) || s.Elapsed > s.Duration + 10f))
                    {
                        InLull = true;
                        LullTimer = 1.6f;
                    }
                }
            }

            // Advance side column blocks toward squad front
            for (int side = -1; side <= 1; side += 2)
            {
                int count = 0;
                for (int i = 0; i < Crates.Count; i++)
                {
                    CrateState c = Crates[i];
                    if (c.IsBlockColumnItem && !c.Dead && c.ColumnSide == side)
                    {
                        float targetZ = SquadZ + 9.5f + count * 3.1f;
                        if (c.Z > targetZ) c.Z = Math.Max(targetZ, c.Z - dt * 10f);
                        if (c.RiseProgress < 1f) c.RiseProgress = Math.Min(1f, c.RiseProgress + dt * 2.2f);
                        count++;
                    }
                }
                if (Phase == GamePhase.Run)
                {
                    while (count < 4)
                    {
                        PushColumnBlock(side, count);
                        count++;
                    }
                }
            }
        }

        private void SpawnBarrelsForSurge()
        {
            float hp = Math.Max(4f, Soldiers.Count * 0.28f);
            Barrels.Add(new BarrelState { Id = _nextId++, X = -2.4f, Z = SquadZ + 22f, Hp = hp, MaxHp = hp });
            Barrels.Add(new BarrelState { Id = _nextId++, X = 2.4f, Z = SquadZ + 23.5f, Hp = hp, MaxHp = hp });
        }

        private void GenerateRunCourse()
        {
            float z = 34f;
            int estSquad = Save.StartingSoldiers;
            int slot = 0;
            float end = LevelLength - 30f;

            var cratePool = GameCatalog.UnlockedPowers(Level, true);
            var tokenPool = GameCatalog.UnlockedPowers(Level, false);

            while (z < end)
            {
                GatePanelState good = (estSquad < 40 && NextFloat() < 0.34f)
                    ? new GatePanelState { Kind = GateKind.Multiply, Value = (estSquad < 14 && NextFloat() < 0.35f) ? 3 : 2 }
                    : new GatePanelState { Kind = GateKind.Add, Value = (int)Math.Round(Rand(10f, 18f) + Level * 1.4f) };

                GatePanelState bad = (NextFloat() < 0.22f && estSquad > 12)
                    ? new GatePanelState { Kind = GateKind.Divide, Value = 2 }
                    : new GatePanelState { Kind = GateKind.Add, Value = -(int)Math.Round(Rand(12f, 20f) + Level * 0.8f) };

                bool goodLeft = NextFloat() < 0.5f;
                var gate = new GateState
                {
                    Id = _nextId++,
                    Z = z,
                    Left = goodLeft ? good : bad,
                    Right = goodLeft ? bad : good,
                    HitsPerValue = Math.Max(1.6f, 1.8f + Level * 0.35f)
                };
                gate.Left.CenterX = -GameCatalog.RoadHalfWidth * 0.5f;
                gate.Right.CenterX = GameCatalog.RoadHalfWidth * 0.5f;
                Gates.Add(gate);

                estSquad = Math.Min(MaxSoldiers, good.Kind == GateKind.Multiply ? estSquad * good.Value : estSquad + good.Value);

                // Spawn power token or crate between gate and horde
                if (slot % 2 == 1 && tokenPool.Count > 0)
                {
                    PowerUpId tok = tokenPool[_rng.Next(tokenPool.Count)];
                    Tokens.Add(new TokenState
                    {
                        Id = _nextId++,
                        X = Rand(-3.6f, 3.6f),
                        Z = z + 11f,
                        Power = tok,
                        Phase = Rand(0f, 6.28f)
                    });
                }

                // Weapon / power crate
                PowerUpId loot = slot == 0 && Level >= 2 ? PowerUpId.WeaponRocket :
                    (cratePool.Count > 0 ? cratePool[_rng.Next(cratePool.Count)] : PowerUpId.Reinforcements);
                float crateHp = Math.Max(6f, (4f + estSquad * 0.45f) * (1f + Level * 0.08f));
                Crates.Add(new CrateState
                {
                    Id = _nextId++,
                    X = Rand(-3.6f, 3.6f),
                    Y = 0.625f,
                    Z = z + 16f,
                    Loot = loot,
                    Hp = crateHp,
                    MaxHp = crateHp
                });

                // Roadside MEGA cache once per level from Level 2
                if (slot == 2 && Level >= 2)
                {
                    float megaHp = Math.Max(16f, estSquad * Save.FireRatePerSoldier * 2.4f);
                    Crates.Add(new CrateState
                    {
                        Id = _nextId++,
                        X = (NextFloat() < 0.5f ? -1f : 1f) * 3.8f,
                        Y = 0.85f,
                        Z = z + 21f,
                        Size = 1.7f,
                        Loot = PowerUpId.MegaCache,
                        IsMega = true,
                        IsSmartResolved = true,
                        Hp = megaHp,
                        MaxHp = megaHp
                    });
                }

                // 2-3 explosive red fuel barrels in every horde zone
                int barrelCount = NextFloat() < 0.45f ? 3 : 2;
                float barrelHp = Math.Max(4f, estSquad * 0.28f);
                for (int bi = 0; bi < barrelCount; bi++)
                {
                    float bx = barrelCount == 2
                        ? (bi == 0 ? Rand(-3.8f, -1.0f) : Rand(1.0f, 3.8f))
                        : -3.5f + bi * 3.5f + Rand(-0.4f, 0.4f);
                    float bz = Rand(z + 21f, z + 27f);
                    Barrels.Add(new BarrelState
                    {
                        Id = _nextId++,
                        X = bx,
                        Z = bz,
                        Hp = barrelHp,
                        MaxHp = barrelHp
                    });
                }

                Hordes.Add(new HordeTrigger { TriggerZ = z + 25f });
                z += Rand(42f, 52f);
                slot++;
            }

            // Pre-boss explosive barrel pair + guaranteed rocket supply drop
            float preBossHp = Math.Max(4f, estSquad * 0.28f);
            Barrels.Add(new BarrelState { Id = _nextId++, X = -2.6f, Z = LevelLength - 22f, Hp = preBossHp, MaxHp = preBossHp });
            Barrels.Add(new BarrelState { Id = _nextId++, X = 2.6f, Z = LevelLength - 22f, Hp = preBossHp, MaxHp = preBossHp });

            if (Level >= 3)
            {
                float dropHp = Math.Max(8f, estSquad * 0.5f);
                Crates.Add(new CrateState
                {
                    Id = _nextId++,
                    X = 0f,
                    Y = 0.625f,
                    Z = LevelLength - 18f,
                    Loot = PowerUpId.WeaponRocket,
                    IsSmartResolved = true,
                    Hp = dropHp,
                    MaxHp = dropHp
                });
            }
        }

        private void GenerateLastStand()
        {
            int surgeCount = Math.Min(6, 3 + Level / 2);
            for (int k = 0; k < surgeCount; k++)
            {
                int walkers = (int)Math.Round((42 + Level * 12) * (0.75f + k * 0.25f));
                int brutes = (Level >= 2 && k >= surgeCount - 2) ? 1 + Level / 3 : 0;
                Surges.Add(new StandSurgeDef
                {
                    WalkerCount = walkers,
                    BruteCount = brutes,
                    Duration = 7f + k * 1.4f
                });
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int j = 0; j < 4; j++) PushColumnBlock(side, j);
            }
        }

        private void PushColumnBlock(int side, int slotIndex)
        {
            bool isArmory = (side < 0) ^ (Level % 2 == 0);
            PowerUpId loot;
            int bonus = 0;
            if (isArmory)
            {
                int idx = _armoryCounter++;
                if (idx == 0) loot = PowerUpId.WeaponShotgun;
                else if (idx == 1) loot = PowerUpId.RapidFire;
                else if (idx == 2) loot = PowerUpId.WeaponFlamer;
                else if (idx == 3) loot = PowerUpId.WeaponRocket;
                else if (idx == 4) loot = PowerUpId.StandHero;
                else loot = (idx % 3 == 0) ? PowerUpId.WeaponRocket : (idx % 2 == 0 ? PowerUpId.Airstrike : PowerUpId.SentryGun);
            }
            else
            {
                int idx = _supplyCounter++;
                if (idx % 3 == 2)
                {
                    loot = (idx % 2 == 0) ? PowerUpId.HollowPoints : PowerUpId.Shield;
                }
                else
                {
                    loot = PowerUpId.StandPlus;
                    bonus = 3 + idx / 2;
                }
            }

            float hp = Math.Max(10f, Soldiers.Count * Save.FireRatePerSoldier * 1.8f);
            Crates.Add(new CrateState
            {
                Id = _nextId++,
                X = side * 4.35f,
                Y = 0.65f,
                Z = SquadZ + 9.5f + slotIndex * 3.1f,
                Size = 1.3f,
                Loot = loot,
                Hp = hp,
                MaxHp = hp,
                IsSmartResolved = true,
                IsBlockColumnItem = true,
                ColumnSide = side,
                BlockBonusAmount = bonus,
                RiseProgress = 0f
            });
        }

        private void SpawnHordeAt(float zCenter, int hordeIndex)
        {
            float firstScale = hordeIndex == 0 ? 0.70f : hordeIndex == 1 ? 0.90f : 1f;
            int want = Math.Max(36, (int)Math.Round((Soldiers.Count * Rand(2.2f, 3.1f) * (1.35f + Level * 0.08f) + 28 + Level * 6) * firstScale));
            int avail = Math.Max(0, MaxZombies - 12 - Zombies.Count);
            want = Math.Min(want, avail);
            int clumpCount = want >= 60 ? 6 : want >= 36 ? 5 : 4;
            float spanWidth = (GameCatalog.RoadHalfWidth - 0.6f) * 2f;

            for (int c = 0; c < clumpCount; c++)
            {
                float cx = -(GameCatalog.RoadHalfWidth - 0.6f) + c * (spanWidth / Math.Max(1, clumpCount - 1)) + Rand(-0.35f, 0.35f);
                int count = want / clumpCount + (c < (want % clumpCount) ? 1 : 0);
                for (int i = 0; i < count; i++)
                {
                    if (Zombies.Count >= MaxZombies - 8) break;
                    float ox = Rand(-1.05f, 1.05f);
                    float oz = Rand(-5.5f, 9.5f);
                    float clampedX = Math.Clamp(cx + ox, -GameCatalog.RoadHalfWidth + 0.5f, GameCatalog.RoadHalfWidth - 0.5f);
                    SpawnZombie(clampedX, zCenter + oz, ZombieKind.Walker, c + 1, ox, cx, false);
                }
            }

            if (Level >= 2 && hordeIndex >= 1)
            {
                int brutes = 1 + (Level >= 5 ? 1 : 0);
                for (int b = 0; b < brutes; b++)
                {
                    SpawnZombie(Rand(-3.2f, 3.2f), zCenter + 1.5f + b * 2f, ZombieKind.Brute, 0, 0f, 0f, false);
                }
            }
        }

        private void SpawnZombie(float x, float z, ZombieKind kind, int groupId, float ox, float gx, bool tide)
        {
            if (Zombies.Count >= MaxZombies) return;
            float hp = kind == ZombieKind.Brute
                ? 18f + Level * 6.5f
                : (2.0f + Level * 0.85f + Level * Level * 0.02f) * Math.Min(1f, 0.55f + Level * 0.15f);
            float spd = kind == ZombieKind.Brute ? Rand(1.1f, 1.5f) : Rand(1.3f, 2.1f) + Level * 0.06f;
            float scale = kind == ZombieKind.Brute ? 1.75f : Rand(0.92f, 1.08f);
            string model = kind == ZombieKind.Brute
                ? GameCatalog.BruteModels[_rng.Next(GameCatalog.BruteModels.Length)]
                : GameCatalog.WalkerModels[_rng.Next(GameCatalog.WalkerModels.Length)];

            Zombies.Add(new ZombieState
            {
                Id = _nextId++,
                Kind = kind,
                ModelName = model,
                X = x,
                Y = 0f,
                Z = z,
                Yaw = 0f,
                Scale = scale,
                Hp = hp,
                MaxHp = hp,
                BaseSpeed = spd,
                AnimPhase = Rand(0f, 6.28f),
                BitesRemaining = kind == ZombieKind.Brute ? 3 : 1,
                TintColor = kind == ZombieKind.Brute ? ColorRgb.FromHex("#3b2f45") : ShirtTints[_rng.Next(ShirtTints.Length)],
                GroupId = groupId,
                GroupOffsetX = ox,
                GroupBaseX = gx,
                IsTideWalker = tide
            });
        }

        public void SpawnBoss(float bossZ)
        {
            BossDef bd = CurrentBossDef;
            float cappedSquad = Math.Min(110f, Math.Max(12, Soldiers.Count));
            float squadFactor = Mode == GameMode.LastStand ? (8f + cappedSquad * 0.55f) : (cappedSquad * 0.72f);
            float fpsMult = Save.FirstPersonBossEnabled ? 1.25f : 1f;
            float bossHp = (float)Math.Round(26f * squadFactor * Save.DamageMultiplier * (Save.FireRatePerSoldier / 3.4f) * (1f + Level * 0.06f) * bd.HpMultiplier * fpsMult);
            float scale = Math.Min(7f, 4.4f * bd.SizeMultiplier * (1f + Math.Min(0.6f, (Level - 1) * 0.06f)));

            var boss = new ZombieState
            {
                Id = _nextId++,
                Kind = ZombieKind.Boss,
                ModelName = bd.ModelName,
                X = 0f,
                Y = 0f,
                Z = bossZ,
                Scale = scale,
                Hp = bossHp,
                MaxHp = bossHp,
                BaseSpeed = bd.Speed,
                BossDef = bd,
                RoarTimer = 1.9f,
                TintColor = bd.IsMoltenKaiju ? ColorRgb.FromHex("#ff5a1f") : ColorRgb.FromHex("#5a1f18")
            };

            // Initialize per-limb hitboxes (torso, head, L/R arms, L/R legs)
            int limbMax = Math.Max(12, (int)(bossHp * 0.22f));
            for (int i = 0; i < 6; i++)
            {
                boss.LimbMaxHp[i] = i == 0 ? (int)(bossHp * 0.9f) : limbMax;
                boss.LimbHp[i] = boss.LimbMaxHp[i];
            }

            Zombies.Add(boss);
            Phase = GamePhase.BossIntro;
            IntroTimer = 1.6f;
            CameraMode = CameraViewMode.BossReveal;

            Emit(SimEventType.BannerNotice, new Vec3(boss.X, 2f, boss.Z), bd.Name, bd.Tagline, ColorRgb.FromHex("#ff6a5a"));
            Emit(SimEventType.AudioCue, new Vec3(boss.X, 1f, boss.Z), "roar", "", ColorRgb.FromHex("#ff6a5a"));
            Emit(SimEventType.CameraImpulse, new Vec3(0f, 0f, SquadZ), "", "", ColorRgb.FromHex("#ffffff"), 0.5f);
        }

        private void AddSoldier(bool instant)
        {
            if (Soldiers.Count >= MaxSoldiers) return;
            bool isLeader = Soldiers.Count == 0;
            ColorRgb[] palette = Save.TacticalBlueSquad ? SoldierColors : ClassicColors;
            ColorRgb col = isLeader
                ? (Save.TacticalBlueSquad ? ColorRgb.FromHex("#1b4fd8") : ColorRgb.FromHex("#ff7a1a"))
                : palette[_rng.Next(palette.Length)];

            Soldiers.Add(new SoldierState
            {
                Id = _nextId++,
                IsLeader = isLeader,
                Cooldown = Rand(0f, 0.25f),
                AnimPhase = Rand(0f, 6.28f),
                PopScale = instant ? 1f : 0f,
                UniformColor = col
            });
        }

        private void SetSquadCount(int target)
        {
            target = Math.Clamp(target, 0, MaxSoldiers);
            int cur = Soldiers.Count;
            if (target > cur)
            {
                for (int i = cur; i < target; i++) AddSoldier(false);
            }
            else if (target < cur)
            {
                for (int i = cur - 1; i >= target; i--) EmitSoldierLossEffects(Soldiers[i]);
                Soldiers.RemoveRange(target, cur - target);
            }
            LayoutSquad(false);
        }

        private void LayoutSquad(bool snap)
        {
            int n = Soldiers.Count;
            float spacing = n > 80 ? 0.34f : 0.40f;
            SquadRadius = Math.Min(3.6f, spacing * (float)Math.Sqrt(Math.Max(1, n - 1)) + 0.35f);
            for (int i = 0; i < n; i++)
            {
                SoldierState s = Soldiers[i];
                if (s.IsLeader)
                {
                    s.TargetOffsetX = 0f;
                    s.TargetOffsetZ = SquadRadius + 0.45f; // front of pack (+Z forward)
                }
                else
                {
                    int k = i - 1;
                    float r = Math.Min(SquadRadius, spacing * (float)Math.Sqrt(k + 0.5f));
                    float a = k * 2.39996f;
                    s.TargetOffsetX = (float)Math.Cos(a) * r;
                    s.TargetOffsetZ = -(float)Math.Sin(a) * r * 0.78f - 0.15f;
                }
                if (snap)
                {
                    s.OffsetX = s.TargetOffsetX;
                    s.OffsetZ = s.TargetOffsetZ;
                }
            }
        }

        private void UpdateSquadFormation(float dt)
        {
            for (int i = 0; i < Soldiers.Count; i++)
            {
                SoldierState s = Soldiers[i];
                s.OffsetX += (s.TargetOffsetX - s.OffsetX) * Math.Min(1f, dt * 8f);
                s.OffsetZ += (s.TargetOffsetZ - s.OffsetZ) * Math.Min(1f, dt * 8f);
                s.PopScale = Math.Min(1f, s.PopScale + dt * 4f);
                s.AnimPhase += dt * (SquadVelocity > 0.2f ? 11f : 4f);
            }
        }

        private void FireSquadWeapons(float dt)
        {
            if (Soldiers.Count == 0) return;

            int capShooters = 65;
            float dmgMult = Save.DamageMultiplier *
                            (PowerRemaining(PowerUpId.HollowPoints) > 0f ? 2f : 1f) *
                            (HeroAlly != null && !HeroAlly.Down && !HeroAlly.Jumping ? 2f : 1f);
            float swarmDpsScale = Soldiers.Count > capShooters ? Soldiers.Count / (float)capShooters : 1f;
            float rateMult = (PowerRemaining(PowerUpId.RapidFire) > 0f ? 2.4f : 1f) *
                             GameCatalog.GetWeapon(ActiveWeapon).FireRateMultiplier;
            float baseInterval = 1f / (Save.FireRatePerSoldier * rateMult);

            ZombieState boss = Boss;
            ZombieState brute = FindNearestThreat(ZombieKind.Brute, GameCatalog.WeaponRange);

            int stride = Soldiers.Count > capShooters ? Math.Max(1, (Soldiers.Count - 1) / (capShooters - 1)) : 1;
            _fireRoundRobin = (_fireRoundRobin + 1) % Math.Max(1, stride);

            for (int i = 0; i < Soldiers.Count; i++)
            {
                SoldierState s = Soldiers[i];
                s.Cooldown -= dt * (s.IsLeader ? 2.2f : 1f);
                if (s.Cooldown > 0f) continue;

                s.Cooldown += baseInterval;
                bool activeShooter = s.IsLeader || stride == 1 || ((i - 1) % stride == _fireRoundRobin);
                if (!activeShooter) continue;

                float sx = Math.Clamp(SquadX + s.OffsetX, -GameCatalog.RoadHalfWidth + 0.3f, GameCatalog.RoadHalfWidth - 0.3f);
                float sz = SquadZ + s.OffsetZ;
                float projDmg = dmgMult * (s.IsLeader ? 1f : swarmDpsScale);

                ZombieState target = (Phase == GamePhase.BossFight && boss != null && !boss.IsDying)
                    ? boss
                    : (brute != null && (s.IsLeader || i % 3 != 0)) ? brute : FindNearestThreat(null, GameCatalog.WeaponRange, sx);

                if (ActiveWeapon == WeaponId.Flamer && !s.IsLeader)
                {
                    // Flamethrower fires short wide cone ahead
                    Emit(SimEventType.FlameJet, new Vec3(sx, 1f, sz + 0.6f), new Vec3(0f, 0f, 1f),
                        ColorRgb.FromHex("#ff7a2e"), 1f);
                    for (int zi = 0; zi < Zombies.Count; zi++)
                    {
                        ZombieState z = Zombies[zi];
                        if (!z.IsDying && z.Z >= sz && z.Z - sz <= 12.5f && Math.Abs(z.X - sx) <= 2.4f)
                        {
                            z.BurnTimer = Math.Max(z.BurnTimer, 3.2f);
                            DamageZombie(z, 1.35f * projDmg, DamageCause.Fire, sx, sz, BodyPartMask.Torso);
                        }
                    }
                    continue;
                }

                if (ActiveWeapon == WeaponId.Rocket && !s.IsLeader)
                {
                    SpawnRocket(sx, sz + 0.7f, target, 5.2f * projDmg);
                    continue;
                }

                float ang = 0f;
                if (Phase == GamePhase.BossFight && Save.FirstPersonBossEnabled)
                {
                    ang = AimYaw + Rand(-0.025f, 0.025f);
                }
                else if (target != null)
                {
                    ang = Math.Clamp((float)Math.Atan2(target.X - sx, Math.Max(2f, target.Z - sz)), -0.45f, 0.45f) + Rand(-0.025f, 0.025f);
                }
                else
                {
                    ang = Rand(-0.025f, 0.025f);
                }

                if (ActiveWeapon == WeaponId.Shotgun && !s.IsLeader)
                {
                    for (int p = -2; p <= 2; p++)
                    {
                        SpawnBullet(sx, sz + 0.6f, ang + p * 0.08f, 0.72f * projDmg, s.IsLeader, 17f);
                    }
                    Emit(SimEventType.AudioCue, new Vec3(sx, 1f, sz), "shotgun", "", ColorRgb.FromHex("#ffb15a"));
                }
                else
                {
                    SpawnBullet(sx, sz + 0.6f, ang, projDmg * (s.IsLeader ? 1.4f : 1f), s.IsLeader, GameCatalog.WeaponRange);
                    if (PowerRemaining(PowerUpId.SpreadShot) > 0f)
                    {
                        SpawnBullet(sx, sz + 0.6f, ang - 0.13f, projDmg, false, GameCatalog.WeaponRange);
                        SpawnBullet(sx, sz + 0.6f, ang + 0.13f, projDmg, false, GameCatalog.WeaponRange);
                    }
                    if (i == 0 || _shotCounter++ % 5 == 0)
                    {
                        Emit(SimEventType.AudioCue, new Vec3(sx, 1f, sz), s.IsLeader ? "minigun" : "rifle", "", ColorRgb.FromHex("#ffd447"));
                    }
                }
            }
        }

        private void SpawnBullet(float x, float z, float angle, float damage, bool isLeader, float range)
        {
            if (Projectiles.Count >= MaxBullets) return;
            float vx = (float)Math.Sin(angle) * GameCatalog.BulletSpeed;
            float vz = (float)Math.Cos(angle) * GameCatalog.BulletSpeed;
            Projectiles.Add(new ProjectileState
            {
                Id = _nextId++,
                IsRocket = false,
                IsHeroShot = isLeader,
                X = x,
                Y = 0.95f,
                Z = z,
                Vx = vx,
                Vz = vz,
                Speed = GameCatalog.BulletSpeed,
                Life = range / GameCatalog.BulletSpeed,
                Damage = damage
            });
            Emit(SimEventType.MuzzleFlash, new Vec3(x, 1.05f, z + 0.25f), new Vec3(vx, 0f, vz),
                isLeader ? ColorRgb.FromHex("#fff0a8") : ColorRgb.FromHex("#ffb347"), 1f);
        }

        private void SpawnRocket(float x, float z, ZombieState target, float damage)
        {
            if (Projectiles.Count >= MaxBullets) return;
            float tx = target != null ? target.X : x;
            float tz = target != null ? target.Z : z + 20f;
            float a = Math.Clamp((float)Math.Atan2(tx - x, Math.Max(3f, tz - z)), -0.35f, 0.35f) + Rand(-0.04f, 0.04f);
            float vx = (float)Math.Sin(a);
            float vz = (float)Math.Cos(a);
            Projectiles.Add(new ProjectileState
            {
                Id = _nextId++,
                IsRocket = true,
                X = x,
                Y = 0.95f,
                Z = z,
                Vx = vx,
                Vz = vz,
                Speed = 14f,
                Life = 1.9f,
                Damage = damage,
                Wobble = Rand(0f, 6.28f)
            });
            Emit(SimEventType.RocketLaunch, new Vec3(x, 0.95f, z), new Vec3(vx, 0f, vz), ColorRgb.FromHex("#ff6a2b"), 1f);
        }

        private void UpdateProjectiles(float dt)
        {
            for (int i = 0; i < Projectiles.Count; i++)
            {
                ProjectileState p = Projectiles[i];
                if (p.Dead) continue;

                float prevZ = p.Z;
                if (p.IsRocket)
                {
                    p.Speed = Math.Min(34f, p.Speed + 45f * dt);
                    p.Wobble += dt * 18f;
                    float nx = p.X + (p.Vx * p.Speed + (float)Math.Sin(p.Wobble) * 0.6f) * dt;
                    float nz = p.Z + p.Vz * p.Speed * dt;
                    p.X = nx;
                    p.Z = nz;
                }
                else
                {
                    float nx = p.X + p.Vx * dt;
                    float nz = p.Z + p.Vz * dt;
                    Emit(SimEventType.ShotTracer, new Vec3(p.X, p.Y, p.Z), new Vec3(nx, p.Y, nz),
                        PowerRemaining(PowerUpId.HollowPoints) > 0f ? ColorRgb.FromHex("#ff4d4d") :
                        PowerRemaining(PowerUpId.RapidFire) > 0f ? ColorRgb.FromHex("#ff9a2e") :
                        ColorRgb.FromHex("#ffcf6b"), p.IsHeroShot ? 1.4f : 1f);
                    p.X = nx;
                    p.Z = nz;
                }
                p.Life -= dt;

                // Gate shooting (turns red add gates blue)
                for (int gi = 0; gi < Gates.Count; gi++)
                {
                    GateState g = Gates[gi];
                    if (g.Passed) continue;
                    if (prevZ <= g.Z && p.Z > g.Z)
                    {
                        GatePanelState panel = p.X < 0f ? g.Left : g.Right;
                        if (panel.Kind == GateKind.Add)
                        {
                            float mult = p.IsRocket ? 2f : 1f;
                            panel.HitsAccumulated += (p.Damage / Math.Max(0.1f, Save.DamageMultiplier)) * mult;
                            float need = g.HitsPerValue + Soldiers.Count * 1.6f;
                            panel.Progress = Math.Min(1f, panel.HitsAccumulated / need);
                            panel.FlashTimer = 0.12f;
                            if (panel.HitsAccumulated >= need)
                            {
                                panel.HitsAccumulated = 0f;
                                panel.Progress = 0f;
                                panel.Value++;
                            }
                        }
                    }
                }

                // Crate hits
                for (int ci = 0; ci < Crates.Count; ci++)
                {
                    CrateState c = Crates[ci];
                    if (c.Dead) continue;
                    float half = c.Size * 0.55f;
                    if (Math.Abs(p.X - c.X) <= half && p.Z >= c.Z - half && prevZ <= c.Z + half)
                    {
                        if (p.IsRocket)
                        {
                            DetonateRocket(p, null);
                            break;
                        }
                        DamageCrate(c, p.Damage);
                        p.Dead = true;
                        break;
                    }
                }
                if (p.Dead) continue;

                // Explosive Barrel hits
                for (int bi = 0; bi < Barrels.Count; bi++)
                {
                    BarrelState b = Barrels[bi];
                    if (b.Dead) continue;
                    if (Math.Abs(p.X - b.X) <= b.Radius && p.Z >= b.Z - b.Radius && prevZ <= b.Z + b.Radius)
                    {
                        if (p.IsRocket)
                        {
                            DetonateRocket(p, null);
                            break;
                        }
                        DamageBarrel(b, p.Damage);
                        p.Dead = true;
                        break;
                    }
                }
                if (p.Dead) continue;

                // Zombie hits
                for (int zi = 0; zi < Zombies.Count; zi++)
                {
                    ZombieState z = Zombies[zi];
                    if (z.IsDying) continue;
                    float hitRadius = 0.45f * z.Scale + (z.Kind == ZombieKind.Boss ? 0.8f : 0.15f);
                    if (Math.Abs(p.X - z.X) <= hitRadius && p.Z >= z.Z - 0.5f * z.Scale && prevZ <= z.Z + 0.8f * z.Scale)
                    {
                        if (p.IsRocket)
                        {
                            DetonateRocket(p, z);
                            break;
                        }
                        BodyPartMask aimedPart = ResolveAimedBodyPart(z, p.X, p.Y);
                        DamageZombie(z, p.Damage, DamageCause.Bullet, p.X, p.Z, aimedPart);
                        p.Dead = true;
                        break;
                    }
                }

                if (p.Life <= 0f)
                {
                    if (p.IsRocket && !p.Dead) DetonateRocket(p, null);
                    else p.Dead = true;
                }
            }

            Projectiles.RemoveAll(pr => pr.Dead);
        }

        private BodyPartMask ResolveAimedBodyPart(ZombieState z, float hitX, float hitY)
        {
            if (z.Kind != ZombieKind.Boss) return BodyPartMask.Torso;
            if (Save.FirstPersonBossEnabled && Phase == GamePhase.BossFight)
            {
                if (AimPitch > 0.14f) return BodyPartMask.Head;
                if (AimPitch < -0.07f) return (hitX < z.X) ? BodyPartMask.LeftLeg : BodyPartMask.RightLeg;
                if (hitX < z.X - 0.45f * z.Scale) return BodyPartMask.LeftArm;
                if (hitX > z.X + 0.45f * z.Scale) return BodyPartMask.RightArm;
                return BodyPartMask.Torso;
            }
            float r = NextFloat();
            if (r < 0.16f) return BodyPartMask.LeftArm;
            if (r < 0.32f) return BodyPartMask.RightArm;
            if (r < 0.46f) return BodyPartMask.LeftLeg;
            if (r < 0.60f) return BodyPartMask.RightLeg;
            return r < 0.80f ? BodyPartMask.Head : BodyPartMask.Torso;
        }

        private void DetonateRocket(ProjectileState r, ZombieState directHit)
        {
            r.Dead = true;
            Emit(SimEventType.Explosion, new Vec3(r.X, 0.55f, r.Z), Vec3.Zero, ColorRgb.FromHex("#ff6a2b"), 1.7f);
            Emit(SimEventType.ScorchDecal, new Vec3(r.X, 0.02f, r.Z), Vec3.Zero, ColorRgb.FromHex("#15161a"), 1.4f);
            Emit(SimEventType.ShockwaveRing, new Vec3(r.X, 0.06f, r.Z), Vec3.Zero, ColorRgb.FromHex("#ff9a2e"), 3.2f);
            Emit(SimEventType.CameraImpulse, new Vec3(r.X, 0f, r.Z), Vec3.Zero, ColorRgb.FromHex("#ffffff"), 0.22f);
            Emit(SimEventType.AudioCue, new Vec3(r.X, 0.5f, r.Z), "explosion", "", ColorRgb.FromHex("#ff6a2b"));

            if (directHit != null)
            {
                DamageZombie(directHit, r.Damage, DamageCause.Blast, r.X, r.Z, BodyPartMask.Torso);
            }
            ApplyBlastDamage(r.X, r.Z, 2.8f, r.Damage);
        }

        private void ApplyBlastDamage(float bx, float bz, float radius, float damage)
        {
            float r2 = radius * radius;
            for (int i = 0; i < Zombies.Count; i++)
            {
                ZombieState z = Zombies[i];
                if (z.IsDying) continue;
                float dx = z.X - bx;
                float dz = z.Z - bz;
                if (dx * dx + dz * dz <= r2 + z.Scale * 0.4f)
                {
                    DamageZombie(z, damage, DamageCause.Blast, bx, bz, BodyPartMask.Torso);
                }
            }
            for (int i = 0; i < Crates.Count; i++)
            {
                CrateState c = Crates[i];
                if (!c.Dead && Math.Abs(c.X - bx) < radius && Math.Abs(c.Z - bz) < radius)
                {
                    DamageCrate(c, damage * 1.6f);
                }
            }
            for (int i = 0; i < Barrels.Count; i++)
            {
                BarrelState b = Barrels[i];
                if (b.Dead || b.DetonateDelay >= 0f) continue;
                float dx = b.X - bx;
                float dz = b.Z - bz;
                if (dx * dx + dz * dz <= r2)
                {
                    DamageBarrel(b, damage * 1.5f);
                }
            }
        }

        public void DamageZombie(ZombieState z, float rawDamage, DamageCause cause, float fromX, float fromZ, BodyPartMask hitPart)
        {
            if (z == null || z.IsDying) return;
            float res = z.Kind == ZombieKind.Boss && z.BossDef != null ? z.BossDef.ResistanceFor(cause) : 0f;
            float dmg = rawDamage * (1f - res);
            z.Hp -= dmg;
            z.FlashTimer = 0.08f;

            // Update Gore-gated wound & blood soak state
            if (Save.GoreEnabled)
            {
                z.GoreAmount = Math.Clamp(1f - (z.Hp / Math.Max(1f, z.MaxHp)), 0f, 1f);
                if (z.Kind == ZombieKind.Boss && cause == DamageCause.Bullet && NextFloat() < 0.35f)
                {
                    Emit(SimEventType.WoundMark, new Vec3(z.X, 1.4f, z.Z), new Vec3(fromX, 1f, fromZ),
                        ColorRgb.FromHex("#4a0d08"), 0.14f, z.Id, hitPart);
                }
            }
            else
            {
                z.GoreAmount = 0f;
                if (cause == DamageCause.Bullet && NextFloat() < 0.25f)
                {
                    Emit(SimEventType.ArcadeSparkBurst, new Vec3(z.X, 1.1f, z.Z), Vec3.Zero,
                        ColorRgb.FromHex("#ffcf6b"), 0.6f);
                }
            }

            // Boss per-limb hitbox severing
            if (z.Kind == ZombieKind.Boss && hitPart != BodyPartMask.None && hitPart != BodyPartMask.Torso)
            {
                int slot = PartMaskToIndex(hitPart);
                if (slot >= 1 && slot <= 5 && (z.SeveredMask & hitPart) == 0 && z.LimbHp[slot] > 0)
                {
                    z.LimbHp[slot] -= (int)Math.Ceiling(dmg);
                    if (z.LimbHp[slot] <= 0 && (slot != 1 || z.Hp <= z.MaxHp * 0.25f))
                    {
                        SeverBossLimb(z, hitPart, slot, fromX, fromZ);
                    }
                }
            }

            if (z.Hp <= 0f)
            {
                KillZombie(z, cause, fromX, fromZ);
            }
            else if (cause == DamageCause.Bullet)
            {
                z.HitTimer = 0.08f;
                z.Knockback = Math.Max(z.Knockback, z.Kind == ZombieKind.Boss ? 0.3f : 1.1f);
            }
        }

        private void SeverBossLimb(ZombieState boss, BodyPartMask part, int slot, float fromX, float fromZ)
        {
            boss.HitTimer = 0.45f;
            boss.Knockback = 1.1f;

            if (slot == 4 || slot == 5)
            {
                boss.IsHopping = true;
                boss.BaseSpeed *= 0.62f;
            }
            else if (slot == 2 || slot == 3)
            {
                boss.BaseSpeed *= 0.92f;
            }

            Emit(SimEventType.CameraImpulse, new Vec3(boss.X, 0f, boss.Z), Vec3.Zero, ColorRgb.FromHex("#ffffff"), 0.55f);

            if (Save.GoreEnabled)
            {
                boss.SeveredMask |= part;
                Emit(SimEventType.SeveredGib, new Vec3(boss.X, 1.4f, boss.Z),
                    new Vec3(boss.X - fromX, 5.2f, boss.Z - fromZ).Normalized,
                    ColorRgb.FromHex("#5c0b07"), boss.Scale, boss.Id, part);
                Emit(SimEventType.BloodSpray, new Vec3(boss.X, 1.6f, boss.Z), Vec3.Zero,
                    ColorRgb.FromHex("#5c0b07"), 1.6f, boss.Id, part);
                Emit(SimEventType.BloodDecal, new Vec3(boss.X, 0.02f, boss.Z), Vec3.Zero,
                    ColorRgb.FromHex("#4a0d08"), 0.9f);
                Emit(SimEventType.FloatingText, new Vec3(boss.X, 3.5f, boss.Z),
                    slot >= 4 ? "LEG OFF!" : slot == 1 ? "SKULL CRACK!" : "ARM OFF!", "",
                    ColorRgb.FromHex("#ff5a4a"));
            }
            else
            {
                // Kid-friendly / Gore-OFF: keep limb visually intact on model or stagger cleanly with armor sparks
                Emit(SimEventType.ArcadeSparkBurst, new Vec3(boss.X, 1.6f, boss.Z), Vec3.Zero,
                    ColorRgb.FromHex("#5fc8ff"), 1.5f);
                Emit(SimEventType.FloatingText, new Vec3(boss.X, 3.5f, boss.Z),
                    slot >= 4 ? "CRIPPLED!" : "STAGGERED!", "",
                    ColorRgb.FromHex("#5fc8ff"));
            }
        }

        private void KillZombie(ZombieState z, DamageCause cause, float fromX, float fromZ)
        {
            z.IsDying = true;
            z.DyingTimer = 0.001f;
            z.HitTimer = 0f;
            z.FlashTimer = 0f;
            Kills++;

            KillCombo++;
            ComboTimer = 2.2f;
            if (KillCombo > 0 && KillCombo % 25 == 0)
            {
                string label = KillCombo >= 100 ? $"{KillCombo}x UNSTOPPABLE!" : KillCombo >= 50 ? $"{KillCombo}x MASSACRE!" : $"{KillCombo}x STREAK!";
                Emit(SimEventType.ComboNotice, new Vec3(z.X, 2.8f, z.Z), label, "", ColorRgb.FromHex("#ffd447"), KillCombo);
            }

            int baseCoins = z.Kind == ZombieKind.Brute ? 4 : z.Kind == ZombieKind.Boss ? 0 : 1;
            CoinsEarnedThisRun += (int)Math.Round(baseCoins * Save.CoinMultiplier);

            float dx = z.X - fromX;
            float dz = z.Z - fromZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) { dx = 0f; dz = 1f; } else { dx /= len; dz /= len; }

            if (cause == DamageCause.Fire)
            {
                z.CharAmount = 1f;
                z.SlideTimer = 0.55f;
                z.SlideX = dx * 0.4f;
                z.SlideZ = dz * 0.4f;
            }
            else if (cause == DamageCause.Blast && z.Kind != ZombieKind.Boss)
            {
                if (Save.GoreEnabled)
                {
                    z.SeveredMask = (BodyPartMask)63;
                    for (int g = 0; g <= 5; g++)
                    {
                        Emit(SimEventType.SeveredGib, new Vec3(z.X, 0.9f, z.Z),
                            new Vec3(dx + Rand(-0.5f, 0.5f), Rand(0.6f, 1.4f), dz + Rand(-0.5f, 0.5f)).Normalized,
                            ColorRgb.FromHex("#5c0b07"), z.Scale, z.Id, (BodyPartMask)(1 << g));
                    }
                    Emit(SimEventType.BloodDecal, new Vec3(z.X, 0.02f, z.Z), Vec3.Zero, ColorRgb.FromHex("#4a0d08"), 0.85f * z.Scale);
                    Emit(SimEventType.RagdollBlast, new Vec3(z.X, 0.9f, z.Z), new Vec3(dx * 7f, 6f, dz * 7f), ColorRgb.FromHex("#5c0b07"), z.Scale, z.Id);
                }
                else
                {
                    z.IsFlying = true;
                    z.FlyVx = dx * Rand(5f, 8f);
                    z.FlyVy = Rand(5f, 8f);
                    z.FlyVz = dz * Rand(5f, 8f);
                    z.FlySpin = Rand(5f, 9f);
                    Emit(SimEventType.NonGoreKnockback, new Vec3(z.X, 0.9f, z.Z), new Vec3(z.FlyVx, z.FlyVy, z.FlyVz),
                        ColorRgb.FromHex("#ffb347"), z.Scale, z.Id);
                    Emit(SimEventType.EnergyDissolve, new Vec3(z.X, 0.9f, z.Z), Vec3.Zero, ColorRgb.FromHex("#5fc8ff"), z.Scale);
                }
            }
            else if (z.Kind != ZombieKind.Boss)
            {
                if (Save.GoreEnabled)
                {
                    float r = NextFloat();
                    if (r < 0.42f)
                    {
                        z.SeveredMask |= BodyPartMask.Head;
                        Emit(SimEventType.SeveredGib, new Vec3(z.X, 1.4f, z.Z), new Vec3(dx * 0.4f, 1f, dz * 0.4f),
                            ColorRgb.FromHex("#6a0c07"), z.Scale, z.Id, BodyPartMask.Head);
                        Emit(SimEventType.BloodSpray, new Vec3(z.X, 1.3f, z.Z), Vec3.Zero, ColorRgb.FromHex("#6a0c07"), 1.0f, z.Id, BodyPartMask.Head);
                    }
                    else if (r < 0.65f)
                    {
                        BodyPartMask arm = NextFloat() < 0.5f ? BodyPartMask.LeftArm : BodyPartMask.RightArm;
                        z.SeveredMask |= arm;
                        Emit(SimEventType.SeveredGib, new Vec3(z.X, 1.1f, z.Z), new Vec3(dx, 0.7f, dz),
                            ColorRgb.FromHex("#5c0b07"), z.Scale, z.Id, arm);
                    }
                    Emit(SimEventType.BloodDecal, new Vec3(z.X + dx * 0.7f, 0.02f, z.Z + dz * 0.7f), Vec3.Zero,
                        ColorRgb.FromHex("#4a0d08"), 0.65f * z.Scale);
                }
                else
                {
                    Emit(SimEventType.ArcadeSparkBurst, new Vec3(z.X, 0.9f, z.Z), Vec3.Zero,
                        ColorRgb.FromHex("#ffd447"), 0.8f);
                }
                z.SlideTimer = cause == DamageCause.Bullet ? 2.0f : 1.1f;
                z.SlideX = dx;
                z.SlideZ = dz;
            }
            else
            {
                // Boss killed!
                if (Save.GoreEnabled)
                {
                    Emit(SimEventType.BloodSpray, new Vec3(z.X, 2.2f, z.Z), Vec3.Zero, ColorRgb.FromHex("#5c0b07"), 2.4f, z.Id);
                    Emit(SimEventType.BloodDecal, new Vec3(z.X, 0.02f, z.Z), Vec3.Zero, ColorRgb.FromHex("#4a0d08"), 2.4f);
                }
                else
                {
                    Emit(SimEventType.EnergyDissolve, new Vec3(z.X, 2.0f, z.Z), Vec3.Zero, ColorRgb.FromHex("#ffc531"), 2.6f);
                }
                TriggerBossFinisher();
            }
        }

        private void TriggerBossFinisher()
        {
            CameraMode = CameraViewMode.SlowMoFinisher;
            FinisherTimer = 0.65f;
            Emit(SimEventType.Explosion, new Vec3(Boss.X, 1.6f, Boss.Z), Vec3.Zero, ColorRgb.FromHex("#ff9a2e"), 2.5f);
            Emit(SimEventType.CameraImpulse, new Vec3(Boss.X, 0f, Boss.Z), Vec3.Zero, ColorRgb.FromHex("#ffffff"), 0.85f);
            Emit(SimEventType.AudioCue, new Vec3(Boss.X, 1f, Boss.Z), "boss_down", "", ColorRgb.FromHex("#ffd447"));
        }

        private void CompleteVictory()
        {
            Phase = GamePhase.Victory;
            CameraMode = CameraViewMode.DynamicLane;
            int survivorBonus = Soldiers.Count * 2;
            int bossBonus = 25 + Level * 12;
            int totalCoins = CoinsEarnedThisRun + (int)Math.Round((survivorBonus + bossBonus) * Save.CoinMultiplier);
            CoinsEarnedThisRun = totalCoins;
            Save.Coins += totalCoins;
            Save.ClearFails(Level, Mode);
            if (Mode == GameMode.LastStand) Save.StandLevel = Math.Max(Save.StandLevel, Level + 1);
            else Save.RunLevel = Math.Max(Save.RunLevel, Level + 1);

            Emit(SimEventType.BannerNotice, new Vec3(SquadX, 0f, SquadZ), "LEVEL CLEAR!",
                $"+{totalCoins} COINS EARNED", ColorRgb.FromHex("#ffd447"));
        }

        private void UpdateZombies(float dt)
        {
            float freezeMult = PowerRemaining(PowerUpId.Freeze) > 0f ? 0.30f : 1f;
            for (int i = 0; i < Zombies.Count; i++)
            {
                ZombieState z = Zombies[i];
                z.FlashTimer = Math.Max(0f, z.FlashTimer - dt);
                if (z.IsDying)
                {
                    z.DyingTimer += dt;
                    if (z.IsFlying)
                    {
                        z.FlyVy -= 18f * dt;
                        z.X += z.FlyVx * dt;
                        z.Y = Math.Max(0f, z.Y + z.FlyVy * dt);
                        z.Z += z.FlyVz * dt;
                        if (z.Y <= 0f) { z.IsFlying = false; z.FlyVx = z.FlyVz = 0f; }
                    }
                    else if (z.SlideTimer > 0f)
                    {
                        float s = Math.Min(z.SlideTimer, dt);
                        z.SlideTimer -= s;
                        z.X = Math.Clamp(z.X + z.SlideX * 2.5f * s, -GameCatalog.RoadHalfWidth + 0.3f, GameCatalog.RoadHalfWidth - 0.3f);
                        z.Z += z.SlideZ * 2.5f * s;
                    }
                    continue;
                }

                if (z.BurnTimer > 0f)
                {
                    z.BurnTimer -= dt;
                    z.CharAmount = Math.Min(0.75f, z.CharAmount + dt * 0.45f);
                    DamageZombie(z, (0.8f + Level * 0.25f) * dt, DamageCause.Fire, z.X, z.Z, BodyPartMask.Torso);
                    if (z.IsDying) continue;
                }

                if (z.HitTimer > 0f)
                {
                    z.HitTimer = Math.Max(0f, z.HitTimer - dt);
                    z.Z += z.Knockback * dt;
                    z.Knockback = Math.Max(0f, z.Knockback - dt * 5f);
                }

                float spd = z.BaseSpeed * freezeMult * (z.HitTimer > 0f ? 0.35f : 1f);
                if (z.Kind == ZombieKind.Boss)
                {
                    if (Phase != GamePhase.BossFight)
                    {
                        spd = 0f;
                    }
                    else
                    {
                        if (!z.HasFinishedOpeningRoar)
                        {
                            z.RoarTimer -= dt;
                            spd = 0f;
                            if (z.RoarTimer <= 0f) z.HasFinishedOpeningRoar = true;
                        }
                        if (!z.Enraged && z.Hp < z.MaxHp * 0.5f)
                        {
                            z.Enraged = true;
                            z.RoarTimer = 1.4f;
                            z.HasFinishedOpeningRoar = false;
                            z.BaseSpeed *= 1.12f;
                            Emit(SimEventType.AudioCue, new Vec3(z.X, 1.5f, z.Z), "roar", "", ColorRgb.FromHex("#ff5a4a"));
                        }
                    }
                }

                float dz = z.Z - SquadZ;
                float vx = 0f;
                if (z.GroupId > 0)
                {
                    float near = Math.Clamp((9f - dz) / 7f, 0f, 1f);
                    float targetX = (z.GroupBaseX + z.GroupOffsetX) * (1f - near) + SquadX * near;
                    vx = Math.Clamp((targetX - z.X) * 1.4f, -1.3f, 1.3f) * freezeMult;
                }
                else
                {
                    vx = Math.Clamp((SquadX - z.X) * 0.6f, -1.1f, 1.1f) * freezeMult;
                }

                z.X = Math.Clamp(z.X + vx * dt, -GameCatalog.RoadHalfWidth + 0.4f, GameCatalog.RoadHalfWidth - 0.4f);
                z.Z -= spd * dt; // Zombies advance from +Z toward squad at smaller Z
                z.AnimPhase += dt * (3f + spd * 2.2f);
                z.Yaw = (float)Math.Atan2(SquadX - z.X, Math.Max(0.5f, z.Z - SquadZ));

                if (z.Kind == ZombieKind.Boss)
                {
                    float standDist = (Save.FirstPersonBossEnabled ? 2.6f + Math.Min(5f, 1.1f * z.Scale) : 2.6f);
                    float stopZ = SquadZ + SquadRadius + standDist;
                    z.IsAttacking = z.Z <= stopZ + 1.4f;
                    if (z.Z <= stopZ)
                    {
                        z.Z = stopZ;
                        StompCooldown -= dt;
                        if (StompCooldown <= 0f && z.HasFinishedOpeningRoar)
                        {
                            StompCooldown = 1.15f;
                            z.LungeTimer = 0.5f;
                            Emit(SimEventType.CameraImpulse, new Vec3(z.X, 0f, z.Z), Vec3.Zero, ColorRgb.FromHex("#ffffff"), 0.7f);
                            Emit(SimEventType.ShockwaveRing, new Vec3(z.X, 0.06f, z.Z - 1.5f), Vec3.Zero, ColorRgb.FromHex("#ff8a5a"), 4.2f);
                            Emit(SimEventType.AudioCue, new Vec3(z.X, 0.5f, z.Z), "stomp", "", ColorRgb.FromHex("#ff8a5a"));

                            if (PowerRemaining(PowerUpId.Shield) > 0f)
                            {
                                ActivePowers[PowerUpId.Shield] = Math.Max(0f, ActivePowers[PowerUpId.Shield] - 2f);
                            }
                            else
                            {
                                float armMult = ((z.SeveredMask & BodyPartMask.LeftArm) != 0 ? 0.8f : 1f) *
                                                ((z.SeveredMask & BodyPartMask.RightArm) != 0 ? 0.8f : 1f);
                                int knock = Math.Clamp((int)Math.Round((2 + Level / 4) * z.BossDef.StompPower * armMult), 1, 4);
                                for (int k = 0; k < knock && Soldiers.Count > 0; k++)
                                {
                                    KillSoldier(_rng.Next(Soldiers.Count));
                                }
                            }
                        }
                    }
                    continue;
                }

                // Hero contact in Last Stand
                if (HeroAlly != null && !HeroAlly.Down && !HeroAlly.Jumping)
                {
                    float hdx = HeroAlly.X - z.X;
                    float hdz = HeroAlly.Z - z.Z;
                    float hr = 0.4f * z.Scale + 0.55f;
                    if (hdx * hdx + hdz * hdz < hr * hr)
                    {
                        if (PowerRemaining(PowerUpId.Shield) > 0f)
                        {
                            DamageZombie(z, 1e6f, DamageCause.Contact, HeroAlly.X, HeroAlly.Z, BodyPartMask.Torso);
                        }
                        else
                        {
                            HeroAlly.Hp--;
                            HeroAlly.FlashTimer = 0.25f;
                            z.BitesRemaining--;
                            if (z.BitesRemaining <= 0) DamageZombie(z, 1e6f, DamageCause.Contact, HeroAlly.X, HeroAlly.Z, BodyPartMask.Torso);
                            else z.Z += 0.6f;
                            if (HeroAlly.Hp <= 0)
                            {
                                HeroAlly.Down = true;
                                Emit(SimEventType.BannerNotice, new Vec3(HeroAlly.X, 1f, HeroAlly.Z), "HERO DOWN", "", ColorRgb.FromHex("#ff6a5a"));
                            }
                        }
                        continue;
                    }
                }

                // Squad contact
                if (z.Z <= SquadZ + SquadRadius + 1.2f && z.Z >= SquadZ - SquadRadius - 1f)
                {
                    float rr = (0.4f * z.Scale + 0.22f);
                    rr *= rr;
                    int hitIndex = -1;
                    for (int s = 0; s < Soldiers.Count; s++)
                    {
                        float sx = SquadX + Soldiers[s].OffsetX;
                        float sz = SquadZ + Soldiers[s].OffsetZ;
                        float sdx = sx - z.X;
                        float sdz = sz - z.Z;
                        if (sdx * sdx + sdz * sdz < rr) { hitIndex = s; break; }
                    }
                    if (hitIndex >= 0)
                    {
                        if (PowerRemaining(PowerUpId.Shield) > 0f)
                        {
                            DamageZombie(z, 1e6f, DamageCause.Contact, SquadX, SquadZ, BodyPartMask.Torso);
                            Emit(SimEventType.ArcadeSparkBurst, new Vec3(z.X, 1f, z.Z), Vec3.Zero, ColorRgb.FromHex("#4fc3ff"), 0.8f);
                        }
                        else
                        {
                            KillSoldier(hitIndex);
                            z.BitesRemaining--;
                            if (z.BitesRemaining <= 0) DamageZombie(z, 1e6f, DamageCause.Contact, SquadX, SquadZ, BodyPartMask.Torso);
                            else z.Z += 0.65f;
                        }
                    }
                }

                if (z.Z < SquadZ - 6f) { z.IsDying = true; z.DyingTimer = 5f; }
                z.IsAttacking = z.Z <= SquadZ + SquadRadius + 2.4f;
            }

            Zombies.RemoveAll(z => z.IsDying && z.DyingTimer > 2.2f);
        }

        private void KillSoldier(int index)
        {
            if (index < 0 || index >= Soldiers.Count) return;
            if (Soldiers[index].IsLeader && Soldiers.Count > 1) index = Soldiers.Count - 1;
            EmitSoldierLossEffects(Soldiers[index]);
            Soldiers.RemoveAt(index);
            SoldiersLostThisRun++;
            LayoutSquad(false);
            Emit(SimEventType.AudioCue, new Vec3(SquadX, 1f, SquadZ), "hurt", "", ColorRgb.FromHex("#ff4d4d"));
        }

        private void EmitSoldierLossEffects(SoldierState s)
        {
            float x = SquadX + s.OffsetX;
            float z = SquadZ + s.OffsetZ;
            Emit(SimEventType.SoldierLost, new Vec3(x, 0.8f, z), Vec3.Zero, s.UniformColor, 1f);
            if (Save.GoreEnabled)
            {
                Emit(SimEventType.BloodSpray, new Vec3(x, 1f, z), Vec3.Zero, ColorRgb.FromHex("#5c0b07"), 0.8f);
                Emit(SimEventType.BloodDecal, new Vec3(x, 0.02f, z), Vec3.Zero, ColorRgb.FromHex("#5c0b07"), 0.45f);
            }
            else
            {
                Emit(SimEventType.ArcadeSparkBurst, new Vec3(x, 1f, z), Vec3.Zero, ColorRgb.FromHex("#5fc8ff"), 0.7f);
            }
        }

        private void UpdateGates(float dt)
        {
            bool boost = PowerRemaining(PowerUpId.GateBoost) > 0f;
            for (int i = 0; i < Gates.Count; i++)
            {
                GateState g = Gates[i];
                g.Left.Boosted = boost && !g.Passed;
                g.Right.Boosted = boost && !g.Passed;
                g.Left.FlashTimer = Math.Max(0f, g.Left.FlashTimer - dt);
                g.Right.FlashTimer = Math.Max(0f, g.Right.FlashTimer - dt);

                if (!g.Passed && SquadZ >= g.Z)
                {
                    g.Passed = true;
                    GatePanelState chosen = SquadX < 0f ? g.Left : g.Right;
                    ApplyGate(chosen);
                }
                if (g.Passed && g.Fade > 0f)
                {
                    g.Fade = Math.Max(0f, g.Fade - dt * 2f);
                }
            }
        }

        private void ApplyGate(GatePanelState panel)
        {
            int cur = Soldiers.Count;
            int target = cur;
            if (panel.Kind == GateKind.Add) target = cur + panel.Value;
            else if (panel.Kind == GateKind.Multiply) target = cur * panel.Value;
            else if (panel.Kind == GateKind.Divide) target = Math.Max(1, cur / Math.Max(1, panel.Value));

            bool boosted = false;
            if (panel.IsGood && PowerRemaining(PowerUpId.GateBoost) > 0f)
            {
                ActivePowers.Remove(PowerUpId.GateBoost);
                boosted = true;
                target = panel.Kind == GateKind.Multiply
                    ? cur * (panel.Value + 1)
                    : cur + panel.Value * 2;
            }

            // Red gates never alone wipe out the last soldier
            if (!panel.IsGood && target < 1) target = 1;
            int diff = target - cur;
            SetSquadCount(target);

            Emit(SimEventType.GatePass, new Vec3(panel.CenterX, 1.8f, SquadZ), Vec3.Zero,
                panel.IsGood ? ColorRgb.FromHex("#4fa8ff") : ColorRgb.FromHex("#ff4d4d"), diff);
            Emit(SimEventType.FloatingText, new Vec3(SquadX, 3.2f, SquadZ + 1f),
                (diff >= 0 ? "+" : "") + diff + (boosted ? " BOOST!" : ""), "",
                panel.IsGood ? ColorRgb.FromHex("#7cc4ff") : ColorRgb.FromHex("#ff6a5a"));
            Emit(SimEventType.AudioCue, new Vec3(SquadX, 1f, SquadZ), panel.IsGood ? "good" : "bad", "", ColorRgb.FromHex("#ffffff"));
        }

        private void UpdateTokens(float dt)
        {
            for (int i = 0; i < Tokens.Count; i++)
            {
                TokenState t = Tokens[i];
                if (t.Dead) continue;
                t.Phase += dt;
                if (Math.Abs(t.Z - SquadZ) < SquadRadius + 0.7f && Math.Abs(t.X - SquadX) < SquadRadius + 0.8f)
                {
                    t.Dead = true;
                    ApplyPowerUp(t.Power);
                    Emit(SimEventType.TokenCollect, new Vec3(t.X, 1.2f, t.Z), Vec3.Zero, GameCatalog.GetPowerUp(t.Power).Color, 1f);
                }
                else if (t.Z < SquadZ - 6f)
                {
                    t.Dead = true;
                }
            }
        }

        private void UpdateCrates(float dt)
        {
            for (int i = 0; i < Crates.Count; i++)
            {
                CrateState c = Crates[i];
                if (c.Dead) continue;
                c.FlashTimer = Math.Max(0f, c.FlashTimer - dt);

                if (!c.IsSmartResolved && c.Z - SquadZ < 45f)
                {
                    c.IsSmartResolved = true;
                    PowerUpId? smart = ChooseSmartCrateLoot(c);
                    if (smart.HasValue) c.Loot = smart.Value;
                }

                if (!c.IsBlockColumnItem && Math.Abs(c.Z - SquadZ) < SquadRadius + c.Size * 0.5f &&
                    Math.Abs(c.X - SquadX) < SquadRadius + c.Size * 0.5f)
                {
                    // Running past breaks open weakened/nearby crates cleanly
                    BreakCrate(c);
                }
                else if (!c.IsBlockColumnItem && c.Z < SquadZ - 6f)
                {
                    c.Dead = true;
                }
            }
        }

        private void UpdateBarrels(float dt)
        {
            for (int i = 0; i < Barrels.Count; i++)
            {
                BarrelState b = Barrels[i];
                if (b.Dead) continue;
                b.FlashTimer = Math.Max(0f, b.FlashTimer - dt);
                if (b.DetonateDelay >= 0f)
                {
                    b.DetonateDelay -= dt;
                    if (b.DetonateDelay <= 0f)
                    {
                        DetonateBarrel(b);
                        continue;
                    }
                }
                if (b.Z < SquadZ - 6f)
                {
                    b.Dead = true;
                }
            }
        }

        public void DamageBarrel(BarrelState b, float damage)
        {
            if (b == null || b.Dead) return;
            b.Hp -= damage;
            b.FlashTimer = 0.08f;
            if (b.Hp <= 0f) DetonateBarrel(b);
        }

        public void DetonateBarrel(BarrelState b)
        {
            if (b == null || b.Dead) return;
            b.Dead = true;
            b.DetonateDelay = -1f;

            Emit(SimEventType.BarrelExplode, new Vec3(b.X, 0.65f, b.Z), Vec3.Zero, ColorRgb.FromHex("#ff551a"), 2.4f);
            Emit(SimEventType.Explosion, new Vec3(b.X, 0.65f, b.Z), Vec3.Zero, ColorRgb.FromHex("#ff6a2b"), 2.4f);
            Emit(SimEventType.ScorchDecal, new Vec3(b.X, 0.02f, b.Z), Vec3.Zero, ColorRgb.FromHex("#15161a"), 2.1f);
            Emit(SimEventType.ShockwaveRing, new Vec3(b.X, 0.08f, b.Z), Vec3.Zero, ColorRgb.FromHex("#ff9a2e"), 5.8f);
            Emit(SimEventType.CameraImpulse, new Vec3(b.X, 0f, b.Z), Vec3.Zero, ColorRgb.FromHex("#ffffff"), 0.42f);
            Emit(SimEventType.AudioCue, new Vec3(b.X, 0.6f, b.Z), "explosion", "", ColorRgb.FromHex("#ff551a"));
            Emit(SimEventType.FloatingText, new Vec3(b.X, 2.2f, b.Z), "BOOM!", "", ColorRgb.FromHex("#ff9a2e"));

            for (int i = 0; i < Barrels.Count; i++)
            {
                BarrelState other = Barrels[i];
                if (other.Dead || other == b || other.DetonateDelay >= 0f) continue;
                float dx = other.X - b.X;
                float dz = other.Z - b.Z;
                if (dx * dx + dz * dz <= 6.5f * 6.5f)
                {
                    other.DetonateDelay = 0.09f;
                }
            }

            float blastDmg = 45f * Save.DamageMultiplier * (1f + Level * 0.25f);
            ApplyBlastDamage(b.X, b.Z, 6.2f, blastDmg);
        }

        private PowerUpId? ChooseSmartCrateLoot(CrateState c)
        {
            int targetMen = Math.Min(MaxSoldiers, 12 + Level * 4);
            if (Soldiers.Count < targetMen * 0.55f) return PowerUpId.Reinforcements;
            if (c.Z > LevelLength - 45f && ActiveWeapon == WeaponId.Flamer) return PowerUpId.WeaponRocket;
            return null;
        }

        public void DamageCrate(CrateState c, float damage)
        {
            if (c.Dead) return;
            c.Hp -= damage;
            c.FlashTimer = 0.08f;
            if (c.Hp <= 0f) BreakCrate(c);
        }

        private void BreakCrate(CrateState c)
        {
            if (c.Dead) return;
            c.Dead = true;
            PowerUpDef def = GameCatalog.GetPowerUp(c.Loot);
            Emit(SimEventType.CrateShatter, new Vec3(c.X, c.Y, c.Z), Vec3.Zero, def.Color, c.Size);
            Emit(SimEventType.AudioCue, new Vec3(c.X, c.Y, c.Z), "crate_break", "", def.Color);

            if (c.Loot == PowerUpId.StandPlus)
            {
                SetSquadCount(Soldiers.Count + Math.Max(1, c.BlockBonusAmount));
                Emit(SimEventType.FloatingText, new Vec3(SquadX, 3.2f, SquadZ + 1f), $"+{c.BlockBonusAmount}", "", def.Color);
            }
            else if (c.Loot == PowerUpId.StandHero)
            {
                HeroAlly = new HeroAllyState
                {
                    Side = c.X > 0f ? 1 : -1,
                    Jumping = true,
                    StartX = c.X,
                    StartY = 1.3f,
                    StartZ = c.Z,
                    X = c.X,
                    Y = 1.3f,
                    Z = c.Z,
                    Hp = 6 + Level / 2,
                    MaxHp = 6 + Level / 2
                };
                Emit(SimEventType.BannerNotice, new Vec3(c.X, 2f, c.Z), "HERO JOINS!", "DOUBLE SQUAD DAMAGE", def.Color);
            }
            else
            {
                ApplyPowerUp(c.Loot);
            }
        }

        public void ApplyPowerUp(PowerUpId id)
        {
            PowerUpDef def = GameCatalog.GetPowerUp(id);
            switch (id)
            {
                case PowerUpId.Reinforcements:
                {
                    int add = Math.Max(3, 3 + Level / 2);
                    SetSquadCount(Soldiers.Count + add);
                    Emit(SimEventType.FloatingText, new Vec3(SquadX, 3f, SquadZ + 1f), $"+{add} MEN", "", def.Color);
                    break;
                }
                case PowerUpId.WeaponShotgun:
                    ActiveWeapon = WeaponId.Shotgun;
                    break;
                case PowerUpId.WeaponFlamer:
                    ActiveWeapon = WeaponId.Flamer;
                    break;
                case PowerUpId.WeaponRocket:
                    ActiveWeapon = WeaponId.Rocket;
                    ActivePowers[PowerUpId.WeaponRocket] = def.Duration;
                    break;
                case PowerUpId.Airstrike:
                    _airstrikeTimer = 2.0f;
                    _airstrikeNextZ = SquadZ + 10f;
                    break;
                case PowerUpId.MegaCache:
                    ActiveWeapon = WeaponId.Rocket;
                    ActivePowers[PowerUpId.WeaponRocket] = 20f;
                    ActivePowers[PowerUpId.HollowPoints] = 9f;
                    ActivePowers[PowerUpId.RapidFire] = 9f;
                    SetSquadCount(Soldiers.Count + 4 + Level / 2);
                    break;
                default:
                    if (def.Duration > 0f)
                    {
                        ActivePowers[id] = def.Duration;
                    }
                    break;
            }

            if (!string.IsNullOrEmpty(def.Hint) && Save.SeenHints.Add(def.Key))
            {
                Emit(SimEventType.BannerNotice, new Vec3(SquadX, 2f, SquadZ), def.Label, def.Hint, def.Color);
            }
            else
            {
                Emit(SimEventType.FloatingText, new Vec3(SquadX, 3f, SquadZ + 1f), def.ShortLabel, "", def.Color);
            }
        }

        private void UpdatePowers(float dt)
        {
            var keys = new List<PowerUpId>(ActivePowers.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                PowerUpId k = keys[i];
                // Timed rockets carried into the boss fight stay active until the boss falls
                if (k == PowerUpId.WeaponRocket && Phase == GamePhase.BossFight) continue;

                float rem = ActivePowers[k] - dt;
                if (rem <= 0f)
                {
                    ActivePowers.Remove(k);
                    if (k == PowerUpId.WeaponRocket && ActiveWeapon == WeaponId.Rocket)
                    {
                        ActiveWeapon = Save.SelectedWeapon != WeaponId.Rocket && Level >= GameCatalog.GetWeapon(Save.SelectedWeapon).UnlockLevel
                            ? Save.SelectedWeapon
                            : WeaponId.Rifle;
                    }
                }
                else
                {
                    ActivePowers[k] = rem;
                }
            }
        }

        private void UpdateHeroAlly(float dt)
        {
            HeroAllyState h = HeroAlly;
            h.FlashTimer = Math.Max(0f, h.FlashTimer - dt);
            float tx = Math.Clamp(SquadX + h.Side * (SquadRadius + 1.15f), -GameCatalog.RoadHalfWidth + 0.7f, GameCatalog.RoadHalfWidth - 0.7f);
            float tz = SquadZ + 0.2f;

            if (h.Jumping)
            {
                h.JumpT += dt;
                float k = Math.Min(1f, h.JumpT / 0.95f);
                h.X = h.StartX + (tx - h.StartX) * k;
                h.Z = h.StartZ + (tz - h.StartZ) * k;
                h.Y = h.StartY * (1f - k) + (float)Math.Sin(k * Math.PI) * 3.4f;
                if (k >= 1f)
                {
                    h.Jumping = false;
                    h.Y = 0f;
                    Emit(SimEventType.HeroImpact, new Vec3(h.X, 0f, h.Z), Vec3.Zero, ColorRgb.FromHex("#ffcc33"), 2.5f);
                    Emit(SimEventType.ShockwaveRing, new Vec3(h.X, 0.06f, h.Z), Vec3.Zero, ColorRgb.FromHex("#ffcc33"), 5f);
                }
                return;
            }
            if (h.Down) return;

            h.X += (tx - h.X) * Math.Min(1f, dt * 5f);
            h.Z = tz;
            ZombieState aim = (Phase == GamePhase.BossFight && Boss != null && !Boss.IsDying)
                ? Boss
                : FindNearestThreat(null, GameCatalog.WeaponRange, h.X);
            if (aim == null) return;

            h.AimYaw = Math.Clamp((float)Math.Atan2(aim.X - h.X, Math.Max(2f, aim.Z - h.Z)), -0.6f, 0.6f);
            h.Cooldown -= dt;
            if (h.Cooldown <= 0f)
            {
                h.Cooldown += 1f / 9f;
                SpawnBullet(h.X + 0.35f, h.Z + 1.1f, h.AimYaw + Rand(-0.03f, 0.03f), Save.DamageMultiplier * 2.6f, true, GameCatalog.WeaponRange);
            }
        }

        private void UpdateSentryTurret(float dt)
        {
            TurretTimer += dt;
            TurretCooldown -= dt;
            if (TurretCooldown > 0f) return;
            ZombieState aim = FindNearestThreat(null, 26f, SquadX);
            if (aim == null) return;
            TurretCooldown = 0.14f;
            float ang = Math.Clamp((float)Math.Atan2(aim.X - (SquadX + 1.2f), Math.Max(2f, aim.Z - SquadZ)), -0.55f, 0.55f);
            SpawnBullet(SquadX + 1.2f, SquadZ + 0.6f, ang, Save.DamageMultiplier * 2.1f, true, 26f);
        }

        private void UpdateSalvageMagnet(float dt)
        {
            _magnetCooldown -= dt;
            if (_magnetCooldown > 0f) return;
            _magnetCooldown = 0.18f;
            for (int i = 0; i < Crates.Count; i++)
            {
                CrateState c = Crates[i];
                if (!c.Dead && c.Z > SquadZ && c.Z - SquadZ < 25f)
                {
                    DamageCrate(c, c.MaxHp * 0.4f);
                }
            }
        }

        private void UpdateAirstrike(float dt)
        {
            _airstrikeTimer = Math.Max(0f, _airstrikeTimer - dt);
            while (_airstrikeTimer > 0f && _airstrikeNextZ < SquadZ + 44f)
            {
                float bx = Rand(-3.2f, 3.2f);
                float bz = _airstrikeNextZ;
                _airstrikeNextZ += 4.5f;
                Emit(SimEventType.AirstrikeShell, new Vec3(bx, 0.4f, bz), Vec3.Zero, ColorRgb.FromHex("#c49bff"), 2.4f);
                Emit(SimEventType.Explosion, new Vec3(bx, 0.5f, bz), Vec3.Zero, ColorRgb.FromHex("#ff6a2b"), 2.2f);
                Emit(SimEventType.ScorchDecal, new Vec3(bx, 0.02f, bz), Vec3.Zero, ColorRgb.FromHex("#15161a"), 2.0f);
                ApplyBlastDamage(bx, bz, 3.6f, Save.DamageMultiplier * 9f);
                break;
            }
        }

        private ZombieState FindNearestThreat(ZombieKind? kindFilter, float maxRange, float fromX = 0f)
        {
            ZombieState best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Zombies.Count; i++)
            {
                ZombieState z = Zombies[i];
                if (z.IsDying) continue;
                if (kindFilter.HasValue && z.Kind != kindFilter.Value) continue;
                float dz = z.Z - SquadZ;
                if (dz < -1f || dz > maxRange) continue;
                float dx = z.X - fromX;
                float d = dz * dz + dx * dx * 0.35f;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = z;
                }
            }
            return best;
        }

        private static int PartMaskToIndex(BodyPartMask mask)
        {
            switch (mask)
            {
                case BodyPartMask.Torso: return 0;
                case BodyPartMask.Head: return 1;
                case BodyPartMask.LeftArm: return 2;
                case BodyPartMask.RightArm: return 3;
                case BodyPartMask.LeftLeg: return 4;
                case BodyPartMask.RightLeg: return 5;
                default: return 0;
            }
        }

        private void Emit(SimEventType type, Vec3 pos, Vec3 endOrDir, ColorRgb color, float magnitude, int intParam = 0, BodyPartMask part = BodyPartMask.None)
        {
            Events.Add(new SimEvent
            {
                Type = type,
                Position = pos,
                EndOrDir = endOrDir,
                Color = color,
                Magnitude = magnitude,
                IntParam = intParam,
                Part = part
            });
        }

        private void Emit(SimEventType type, Vec3 pos, string text, string subText, ColorRgb color, float magnitude = 1f)
        {
            Events.Add(new SimEvent
            {
                Type = type,
                Position = pos,
                Color = color,
                Magnitude = magnitude,
                Text = text,
                SubText = subText
            });
        }

        private float NextFloat() => (float)_rng.NextDouble();
        private float Rand(float min, float max) => min + (max - min) * NextFloat();
    }
}
