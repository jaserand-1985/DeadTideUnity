using DeadTide.Core;
using UnityEngine;
#if UNITY_CINEMACHINE
using Unity.Cinemachine;
#endif

namespace DeadTide.Unity
{
    public sealed class CameraDirector : MonoBehaviour
    {
        private Camera _cam;
        private float _trauma;
        private float _fpsBlend;
        private GameObject _viewmodelGun;

#if UNITY_CINEMACHINE
        private CinemachineImpulseSource _impulseSource;
#endif

        public void Initialize(Camera mainCam)
        {
            _cam = mainCam;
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

            // Slow-mo finisher time dilation during lethal boss hit
            float targetScale = sim.CameraMode == CameraViewMode.SlowMoFinisher ? 0.32f : 1f;
            Time.timeScale = Mathf.Lerp(Time.timeScale, targetScale, Mathf.Min(1f, dt * 12f));

            Vector3 lanePos;
            Vector3 laneLook;
            float targetFov = 54f + Mathf.Min(10f, sim.SquadRadius * 2f);

            if (sim.Mode == GameMode.LastStand)
            {
                lanePos = new Vector3(sim.SquadX * 0.35f, 10.6f + sim.SquadRadius * 0.9f, sim.SquadZ - 9.2f);
                laneLook = new Vector3(sim.SquadX * 0.25f, 1.2f, sim.SquadZ + 17f);
            }
            else
            {
                float pullBack = 10.5f + sim.SquadRadius * 2.3f;
                float height = 9.2f + sim.SquadRadius * 2.0f;
                lanePos = new Vector3(sim.SquadX * 0.48f, height, sim.SquadZ - pullBack);
                laneLook = new Vector3(sim.SquadX * 0.32f, 1.4f, sim.SquadZ + 12f);
            }

            if (sim.CameraMode == CameraViewMode.BossReveal && sim.Boss != null)
            {
                _fpsBlend = Mathf.MoveTowards(_fpsBlend, 0f, dt * 3f);
                Vector3 revealPos = new Vector3(sim.Boss.X + 3.2f, 2.4f, sim.Boss.Z - 7.5f - sim.Boss.Scale);
                Vector3 revealLook = new Vector3(sim.Boss.X, sim.Boss.Scale * 1.3f, sim.Boss.Z);
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, revealPos, Mathf.Min(1f, dt * 4.5f)) + shakeOffset;
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, Quaternion.LookRotation((revealLook - _cam.transform.position).normalized), Mathf.Min(1f, dt * 5.5f));
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 48f, dt * 4f);
                if (_viewmodelGun != null) _viewmodelGun.SetActive(false);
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

            if (_viewmodelGun != null)
            {
                _viewmodelGun.SetActive(_fpsBlend > 0.65f);
                float recoil = Mathf.Sin(Time.time * 28f) * 0.02f * _trauma;
                _viewmodelGun.transform.localPosition = new Vector3(0.28f, -0.24f, 0.52f - recoil);
            }
        }

        private void BuildFirstPersonViewmodel()
        {
            if (_cam == null) return;
            _viewmodelGun = new GameObject("FirstPersonViewmodel");
            _viewmodelGun.transform.SetParent(_cam.transform, false);
            _viewmodelGun.transform.localPosition = new Vector3(0.28f, -0.24f, 0.52f);

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barrel.transform.SetParent(_viewmodelGun.transform, false);
            barrel.transform.localScale = new Vector3(0.09f, 0.10f, 0.55f);
            Destroy(barrel.GetComponent<Collider>());
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(lit);
            m.SetColor("_BaseColor", new Color(0.18f, 0.20f, 0.24f));
            m.SetFloat("_Metallic", 0.75f);
            m.SetFloat("_Smoothness", 0.6f);
            barrel.GetComponent<MeshRenderer>().sharedMaterial = m;
            _viewmodelGun.SetActive(false);
        }
    }
}
