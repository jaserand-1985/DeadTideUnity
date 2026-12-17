using DeadTide.Core;
using UnityEngine;
#if UNITY_CINEMACHINE
using Unity.Cinemachine;
#endif

namespace DeadTide.Unity
{
    public sealed class CameraDirector : MonoBehaviour
    {
        private DeadTideAssetCatalog _catalog;
        private Camera _cam;
        private float _trauma;
        private float _fpsBlend;
        private GameObject _viewmodelRoot;
        private GameObject _viewmodelMinigun;
        private GameObject _viewmodelRocket;

#if UNITY_CINEMACHINE
        private CinemachineImpulseSource _impulseSource;
#endif

        public void Initialize(Camera mainCam)
        {
            _cam = mainCam;
            _catalog = DeadTideAssetCatalog.LoadOrDefault();
#if UNITY_CINEMACHINE
            _impulseSource = GetComponent<CinemachineImpulseSource>();
            if (_impulseSource == null) _impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
#endif
            BuildFirstPersonViewmodel();
        }

        public void AddShake(float amount)
        {
            _trauma = Mathf.Clamp01(Mathf.Max(_trauma, amount));
#if UNITY_CINEMACHINE
            if (_impulseSource != null)
            {
                _impulseSource.GenerateImpulse(amount * 0.45f);
            }
#endif
        }

        public void UpdateCamera(CombatSimulation sim, float dt)
        {
            if (_cam == null || sim == null) return;

            _trauma = Mathf.Max(0f, _trauma - dt * 2.2f);
            float shakeSq = _trauma * _trauma;
            Vector3 shakeOffset = new Vector3(
                (Mathf.PerlinNoise(Time.unscaledTime * 22f, 0f) - 0.5f) * shakeSq * 0.85f,
                (Mathf.PerlinNoise(0f, Time.unscaledTime * 22f) - 0.5f) * shakeSq * 0.85f,
                0f);

            // Live Menu Bridge Showcase Camera
            if (sim.Phase == GamePhase.Menu)
            {
                Time.timeScale = 1f;
                _fpsBlend = 0f;
                if (_viewmodelRoot != null) _viewmodelRoot.SetActive(false);

                float swayX = Mathf.Sin(Time.unscaledTime * 0.45f) * 0.85f;
                Vector3 menuPos = new Vector3(swayX, 12.8f, sim.SquadZ - 11.5f);
                Vector3 menuLook = new Vector3(swayX * 0.2f, 2.2f, sim.SquadZ + 22f);
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, menuPos, Mathf.Min(1f, dt * 6f));
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, Quaternion.LookRotation((menuLook - menuPos).normalized), Mathf.Min(1f, dt * 6f));
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 56f, Mathf.Min(1f, dt * 6f));
                return;
            }

            // Slow-mo finisher time dilation during lethal boss hit
            float targetScale = sim.CameraMode == CameraViewMode.SlowMoFinisher ? 0.32f : 1f;
            Time.timeScale = Mathf.Lerp(Time.timeScale, targetScale, Mathf.Min(1f, dt * 12f));

            Vector3 lanePos;
            Vector3 laneLook;
            float adrFov = sim.PowerRemaining(PowerUpId.Adrenaline) > 0f ? 5f : 0f;
            float targetFov = 55f + Mathf.Min(11f, sim.SquadRadius * 2.2f) + adrFov;

            if (sim.Mode == GameMode.LastStand)
            {
                lanePos = new Vector3(sim.SquadX * 0.35f, 11.6f + sim.SquadRadius * 1.1f, sim.SquadZ - 10.2f);
                laneLook = new Vector3(sim.SquadX * 0.25f, 1.4f, sim.SquadZ + 18f);
            }
            else
            {
                float pullBack = 11.8f + sim.SquadRadius * 2.2f;
                float height = 11.2f + sim.SquadRadius * 2.1f;
                lanePos = new Vector3(sim.SquadX * 0.45f, height, sim.SquadZ - pullBack);
                laneLook = new Vector3(sim.SquadX * 0.30f, 1.5f, sim.SquadZ + 15.5f);
            }

            if (sim.CameraMode == CameraViewMode.BossReveal && sim.Boss != null)
            {
                _fpsBlend = Mathf.MoveTowards(_fpsBlend, 0f, dt * 3f);
                Vector3 revealPos = new Vector3(sim.Boss.X + 3.4f, 2.8f, sim.Boss.Z - 8.5f - sim.Boss.Scale);
                Vector3 revealLook = new Vector3(sim.Boss.X, sim.Boss.Scale * 1.0f, sim.Boss.Z);
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, revealPos, Mathf.Min(1f, dt * 4.5f)) + shakeOffset;
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, Quaternion.LookRotation((revealLook - _cam.transform.position).normalized), Mathf.Min(1f, dt * 5.5f));
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 48f, dt * 4f);
                if (_viewmodelRoot != null) _viewmodelRoot.SetActive(false);
                return;
            }

            bool wantFps = sim.CameraMode == CameraViewMode.FirstPersonBoss && sim.Boss != null;
            _fpsBlend = Mathf.MoveTowards(_fpsBlend, wantFps ? 1f : 0f, dt * 2.6f);

            Vector3 fpsPos = new Vector3(sim.SquadX, 2.05f, sim.SquadZ + sim.SquadRadius + 0.55f);
            Quaternion fpsRot = Quaternion.Euler(-sim.AimPitch * Mathf.Rad2Deg - 4f, sim.AimYaw * Mathf.Rad2Deg, 0f);

            Vector3 finalPos = Vector3.Lerp(lanePos, fpsPos, _fpsBlend) + shakeOffset;
            Quaternion laneRot = Quaternion.LookRotation((laneLook - lanePos).normalized);
            Quaternion finalRot = Quaternion.Slerp(laneRot, fpsRot, _fpsBlend);

            _cam.transform.position = Vector3.Lerp(_cam.transform.position, finalPos, Mathf.Min(1f, dt * 9f));
            _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, finalRot, Mathf.Min(1f, dt * 10f));
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, Mathf.Lerp(targetFov, 64f, _fpsBlend), Mathf.Min(1f, dt * 6f));

            if (_viewmodelRoot != null)
            {
                bool showVm = _fpsBlend > 0.65f;
                _viewmodelRoot.SetActive(showVm);
                if (showVm)
                {
                    bool rocket = sim.ActiveWeapon == WeaponId.Rocket && _viewmodelRocket != null;
                    if (_viewmodelMinigun != null) _viewmodelMinigun.SetActive(!rocket);
                    if (_viewmodelRocket != null) _viewmodelRocket.SetActive(rocket);
                    float recoil = Mathf.Sin(Time.time * 28f) * 0.025f * _trauma;
                    _viewmodelRoot.transform.localPosition = new Vector3(0.30f, -0.24f, 0.56f - recoil);
                }
            }
        }

        private void BuildFirstPersonViewmodel()
        {
            if (_cam == null) return;
            _viewmodelRoot = new GameObject("FirstPersonViewmodel");
            _viewmodelRoot.transform.SetParent(_cam.transform, false);
            _viewmodelRoot.transform.localPosition = new Vector3(0.30f, -0.24f, 0.56f);

            GameObject mainPrefab = _catalog != null ? _catalog.GetWeaponPrefab(WeaponId.Rifle, isLeaderMinigun: true) : null;
            if (mainPrefab != null)
            {
                _viewmodelMinigun = InstantiateWeaponViewmodel(mainPrefab, "ViewmodelMinigun");
            }
            else
            {
                var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                barrel.name = "FallbackViewmodelBarrel";
                barrel.transform.SetParent(_viewmodelRoot.transform, false);
                barrel.transform.localScale = new Vector3(0.09f, 0.10f, 0.55f);
                Destroy(barrel.GetComponent<Collider>());
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var m = new Material(lit);
                m.SetColor("_BaseColor", new Color(0.18f, 0.20f, 0.24f));
                m.SetFloat("_Metallic", 0.75f);
                m.SetFloat("_Smoothness", 0.6f);
                barrel.GetComponent<MeshRenderer>().sharedMaterial = m;
                _viewmodelMinigun = barrel;
            }

            if (_catalog != null && _catalog.WeaponRocket != null)
            {
                _viewmodelRocket = InstantiateWeaponViewmodel(_catalog.WeaponRocket, "ViewmodelRocket");
                _viewmodelRocket.SetActive(false);
            }

            _viewmodelRoot.SetActive(false);
        }

        private GameObject InstantiateWeaponViewmodel(GameObject prefab, string name)
        {
            GameObject go = Instantiate(prefab, _viewmodelRoot.transform, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = Vector3.one * 0.62f;
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
            return go;
        }
    }
}
