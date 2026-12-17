using System;

namespace DeadTide.Core
{
    public enum GameMode
    {
        Run = 0,
        LastStand = 1
    }

    public enum GamePhase
    {
        Menu = 0,
        Run = 1,
        BossIntro = 2,
        BossFight = 3,
        Victory = 4,
        Defeat = 5
    }

    public enum WeaponId
    {
        Rifle = 0,
        Shotgun = 1,
        Rocket = 2,
        Flamer = 3
    }

    public enum PowerUpId
    {
        RapidFire = 0,
        SpreadShot = 1,
        Shield = 2,
        Freeze = 3,
        Airstrike = 4,
        Reinforcements = 5,
        HollowPoints = 6,
        Adrenaline = 7,
        SalvageMagnet = 8,
        GateBoost = 9,
        SentryGun = 10,
        MegaCache = 11,
        WeaponShotgun = 12,
        WeaponRocket = 13,
        WeaponFlamer = 14,
        StandPlus = 15,
        StandHero = 16
    }

    public enum MapThemeId
    {
        Bridge = 0,
        Downtown = 1,
        Forest = 2,
        Desert = 3,
        DeadWoods = 4,
        FactoryDistrict = 5
    }

    public enum MoodId
    {
        SunlitSpectacle = 0,
        GoldenHour = 1,
        Dusk = 2,
        ThickFog = 3,
        Nightfall = 4,
        Mist = 5,
        DeadOfNight = 6,
        FogBank = 7
    }

    public enum GraphicsTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    public enum CameraViewMode
    {
        DynamicLane = 0,
        BossReveal = 1,
        FirstPersonBoss = 2,
        SlowMoFinisher = 3
    }

    public enum ZombieKind
    {
        Walker = 0,
        Brute = 1,
        Boss = 2
    }

    public enum DamageCause
    {
        Bullet = 0,
        Blast = 1,
        Fire = 2,
        Contact = 3,
        Turret = 4
    }

    [Flags]
    public enum BodyPartMask
    {
        None = 0,
        Torso = 1 << 0,
        Head = 1 << 1,
        LeftArm = 1 << 2,
        RightArm = 1 << 3,
        LeftLeg = 1 << 4,
        RightLeg = 1 << 5
    }

    public enum GateKind
    {
        Add = 0,
        Multiply = 1,
        Divide = 2
    }

    public enum SimEventType
    {
        ShotTracer = 0,
        MuzzleFlash = 1,
        RocketLaunch = 2,
        Explosion = 3,
        ShockwaveRing = 4,
        BloodSpray = 5,
        BloodDecal = 6,
        ScorchDecal = 7,
        WoundMark = 8,
        SeveredGib = 9,
        RagdollBlast = 10,
        ArcadeSparkBurst = 11,
        EnergyDissolve = 12,
        NonGoreKnockback = 13,
        CrateShatter = 14,
        GatePass = 15,
        TokenCollect = 16,
        CameraImpulse = 17,
        BannerNotice = 18,
        FloatingText = 19,
        AudioCue = 20,
        SoldierLost = 21,
        HeroImpact = 22,
        AirstrikeShell = 23,
        FlameJet = 24,
        BarrelExplode = 25,
        ComboNotice = 26
    }

    [Serializable]
    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 Zero => new Vec3(0f, 0f, 0f);
        public static Vec3 One => new Vec3(1f, 1f, 1f);

        public float LengthSquared => X * X + Y * Y + Z * Z;
        public float Length => (float)Math.Sqrt(LengthSquared);

        public Vec3 Normalized
        {
            get
            {
                float len = Length;
                return len > 1e-6f ? new Vec3(X / len, Y / len, Z / len) : new Vec3(0f, 0f, 1f);
            }
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        public static Vec3 Lerp(Vec3 a, Vec3 b, float t) => new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        public static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    public struct ColorRgb
    {
        public float R;
        public float G;
        public float B;

        public ColorRgb(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static ColorRgb FromHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return new ColorRgb(1f, 1f, 1f);
            int i = hex[0] == '#' ? 1 : 0;
            if (hex.Length - i < 6) return new ColorRgb(1f, 1f, 1f);
            int r = Convert.ToInt32(hex.Substring(i, 2), 16);
            int g = Convert.ToInt32(hex.Substring(i + 2, 2), 16);
            int b = Convert.ToInt32(hex.Substring(i + 4, 2), 16);
            return new ColorRgb(r / 255f, g / 255f, b / 255f);
        }

        public static ColorRgb Lerp(ColorRgb a, ColorRgb b, float t) =>
            new ColorRgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    public struct InputSnapshot
    {
        public float SteerAxis;
        public bool HasTargetX;
        public float TargetX;
        public bool HoldPressed;
        public float AimYawOffset;
        public float AimPitchOffset;
        public bool FireOverride;
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public Vec3 Position;
        public Vec3 EndOrDir;
        public ColorRgb Color;
        public float Magnitude;
        public int IntParam;
        public BodyPartMask Part;
        public string Text;
        public string SubText;
    }
}
