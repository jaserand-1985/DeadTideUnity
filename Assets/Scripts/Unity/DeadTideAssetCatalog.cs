using DeadTide.Core;
using UnityEngine;

namespace DeadTide.Unity
{
    [CreateAssetMenu(menuName = "Dead Tide/Asset Catalog", fileName = "DeadTideAssetCatalog")]
    public sealed class DeadTideAssetCatalog : ScriptableObject
    {
        public const string ResourcesAssetName = "DeadTideAssetCatalog";

        [Header("Scenery — Buildings & Industrial")]
        public GameObject BuildingMedium;
        public GameObject BuildingSmall;
        public GameObject FactoryComplex;
        public GameObject FactoryHall;
        public GameObject ContainerBlue;
        public GameObject ContainerOrange;
        public GameObject ContainerGrey;

        [Header("Scenery — Foliage & Terrain")]
        public GameObject Pine1;
        public GameObject Pine2;
        public GameObject CommonTree1;
        public GameObject CommonTree2;
        public GameObject Birch1;
        public GameObject DeadTree1;
        public GameObject DeadTree2;
        public GameObject TwistedTree1;
        public GameObject BushCommon;
        public GameObject BushLarge;
        public GameObject Fern1;
        public GameObject GrassTall;
        public GameObject RockBig;
        public GameObject RockMedium1;
        public GameObject RockMedium2;

        [Header("Scenery — Street Props")]
        public GameObject Streetlight;
        public GameObject TrafficLight;
        public GameObject Bollard;
        public GameObject Planter;
        public GameObject StopSign;

        [Header("Bosses & Gameplay Props")]
        public GameObject MagmaTitanPrefab;
        public GameObject ExplosiveBarrel;
        public GameObject SupplyCrate;
        public GameObject MegaCache;

        [Header("Architecture & Environment Props")]
        public GameObject BridgeTower;
        public GameObject BridgeTrussSegment;
        public GameObject JerseyBarrier;
        public GameObject WreckedCar;
        public GameObject Gravestone;
        public GameObject IronFence;
        public GameObject SandstoneMesa;

        [Header("3D Weapon Pickups & Viewmodels")]
        public GameObject WeaponRifle;
        public GameObject WeaponMinigun;
        public GameObject WeaponRocket;
        public GameObject WeaponShotgun;
        public GameObject WeaponFlamer;

        public GameObject GetWeaponPrefab(WeaponId id, bool isLeaderMinigun)
        {
            if (isLeaderMinigun && WeaponMinigun != null) return WeaponMinigun;
            switch (id)
            {
                case WeaponId.Shotgun: return WeaponShotgun != null ? WeaponShotgun : WeaponRifle;
                case WeaponId.Rocket:  return WeaponRocket != null ? WeaponRocket : WeaponRifle;
                case WeaponId.Flamer:  return WeaponFlamer != null ? WeaponFlamer : WeaponRifle;
                default:               return WeaponRifle;
            }
        }

        public GameObject GetCrateWeaponPrefab(PowerUpId loot, bool isMega)
        {
            if (isMega) return WeaponRocket != null ? WeaponRocket : WeaponMinigun;
            switch (loot)
            {
                case PowerUpId.WeaponRocket:  return WeaponRocket;
                case PowerUpId.WeaponShotgun: return WeaponShotgun;
                case PowerUpId.WeaponFlamer:  return WeaponFlamer;
                case PowerUpId.StandHero:     return WeaponMinigun;
                default:                      return null;
            }
        }

        private static DeadTideAssetCatalog _cached;
        public static DeadTideAssetCatalog LoadOrDefault()
        {
            if (_cached != null) return _cached;
            _cached = Resources.Load<DeadTideAssetCatalog>(ResourcesAssetName);
            return _cached;
        }
    }
}
