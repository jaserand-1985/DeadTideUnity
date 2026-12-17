using System;
using System.Collections;
using System.IO;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DeadTide.Unity
{
    public sealed class DeadTideApp : MonoBehaviour
    {
        public Camera ViewCamera;
        public Light SunLight;

        private readonly CombatSimulation _sim = new CombatSimulation();
        private SaveData _save = new SaveData();
        private CrowdRenderer _crowds;
        private WorldBuilder _world;
        private GateAndCrateView _gatesAndCrates;
        private CameraDirector _cameraDirector;
        private CombatVfxAndPhysics _vfx;
        private DeadTideAudio _audio;
        private DeadTideHud _hud;

        private bool _paused;
        private float _dragLastX;
        private float _dragLastY;
        private bool _dragging;
        private bool _dragStartedOnUi;
        private float _dragTargetX;
        private string _savePath;

        public CombatSimulation Simulation => _sim;

        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Color ToColor(ColorRgb c) => new Color(c.R, c.G, c.B, 1f);

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _savePath = Path.Combine(Application.persistentDataPath, "deadtide_save.json");
            LoadSave();

            if (ViewCamera == null) ViewCamera = Camera.main;
            if (SunLight == null) SunLight = RenderSettings.sun;

            _crowds = gameObject.AddComponent<CrowdRenderer>();
            _world = gameObject.AddComponent<WorldBuilder>();
            _gatesAndCrates = gameObject.AddComponent<GateAndCrateView>();
            _cameraDirector = gameObject.AddComponent<CameraDirector>();
            _vfx = gameObject.AddComponent<CombatVfxAndPhysics>();
            _audio = gameObject.AddComponent<DeadTideAudio>();
            _hud = gameObject.AddComponent<DeadTideHud>();

            _crowds.Initialize();
            _world.Initialize(SunLight);
            _gatesAndCrates.Initialize();
            _cameraDirector.Initialize(ViewCamera);
            _vfx.Initialize(_crowds);
            _audio.Initialize();
            _hud.Initialize(this, ViewCamera);

            ApplyGraphicsTier(_save.GraphicsTier);
            ShowMenuPreview();

            string shotsDir = ReadCliArg("-shots");
            if (!string.IsNullOrEmpty(shotsDir))
            {
                StartCoroutine(CaptureShotsTourCoroutine(shotsDir));
            }
        }

        private void Update()
        {
            HandleUtilityKeys();
            float dt = _paused ? 0f : Time.deltaTime;

            if (_sim.Phase == GamePhase.Menu)
            {
                _sim.StepMenuShowcase(dt);
            }
            else if (dt > 0f)
            {
                InputSnapshot input = GatherInput();
                _sim.Step(dt, input);

                for (int i = 0; i < _sim.Events.Count; i++)
                {
                    var ev = _sim.Events[i];
                    if (ev.Type == SimEventType.BannerNotice)
                    {
                        _hud.ShowBanner(ev.Text, ev.SubText, ToColor(ev.Color));
                    }
                    else if (ev.Type == SimEventType.FloatingText)
                    {
                        _hud.SpawnFloatingText(ToUnity(ev.Position), ev.Text, ToColor(ev.Color), 1.0f);
                    }
                    else if (ev.Type == SimEventType.ComboNotice)
                    {
                        _hud.SpawnFloatingText(ToUnity(ev.Position), ev.Text, ToColor(ev.Color), 1.45f);
                    }
                }
            }

            _world.UpdateEnvironment(_sim, Time.deltaTime);
            _gatesAndCrates.Sync(_sim, Time.time);
            _vfx.ProcessEventsAndUpdate(_sim, _cameraDirector, _audio, dt);
            _crowds.RenderFrame(_sim, Time.time);
            _cameraDirector.UpdateCamera(_sim, Time.unscaledDeltaTime);
            _hud.Refresh(_sim, _paused);
        }

        public void StartPlay()
        {
            _paused = false;
            Time.timeScale = 1f;
            _vfx.ClearAll();
            _gatesAndCrates.ClearAll();
            _hud.ClearPopups();
            _sim.StartLevel(_save, _save.ActiveLevel, _save.SelectedMode);
            _world.ApplyLevelEnvironment(_sim);
            SaveDisk();
        }

        public void ReturnToMenu()
        {
            _paused = false;
            Time.timeScale = 1f;
            ShowMenuPreview();
        }

        public void TogglePause()
        {
            if (_sim.Phase == GamePhase.Menu) return;
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
        }

        public void CycleMode()
        {
            _save.SelectedMode = _save.SelectedMode == GameMode.Run ? GameMode.LastStand : GameMode.Run;
            SaveDisk();
        }

        public void CycleMap()
        {
            string[] order = { "auto", "bridge", "downtown", "forest", "desert", "deadwoods", "industrial" };
            int idx = Array.IndexOf(order, _save.SelectedMap);
            _save.SelectedMap = order[(idx + 1) % order.Length];
            ShowMenuPreview();
            SaveDisk();
        }

        public void CycleWeapon()
        {
            int next = ((int)_save.SelectedWeapon + 1) % 4;
            WeaponId w = (WeaponId)next;
            if (w == WeaponId.Rocket || _save.RunLevel < GameCatalog.GetWeapon(w).UnlockLevel)
            {
                w = WeaponId.Rifle;
            }
            _save.SelectedWeapon = w;
            SaveDisk();
        }

        public void CycleGraphicsTier()
        {
            _save.GraphicsTier = (GraphicsTier)(((int)_save.GraphicsTier + 1) % 4);
            ApplyGraphicsTier(_save.GraphicsTier);
            SaveDisk();
        }

        public void ToggleGore()
        {
            _save.GoreEnabled = !_save.GoreEnabled;
            if (!_save.GoreEnabled) _vfx.ClearAll();
            SaveDisk();
        }

        public void ToggleSquadStyle()
        {
            _save.TacticalBlueSquad = !_save.TacticalBlueSquad;
            ShowMenuPreview();
            SaveDisk();
        }

        public void ToggleFirstPersonBoss()
        {
            _save.FirstPersonBossEnabled = !_save.FirstPersonBossEnabled;
            SaveDisk();
        }

        public void BuyUpgrade(UpgradeId id)
        {
            if (_save.TryBuyUpgrade(id))
            {
                _audio.PlayCue("good", Vector3.zero);
                SaveDisk();
            }
            else
            {
                _audio.PlayCue("bad", Vector3.zero);
            }
        }

        public void ResetProgress()
        {
            _save.ResetNewGame();
            SaveDisk();
            ShowMenuPreview();
        }

        private void ShowMenuPreview()
        {
            _vfx.ClearAll();
            _gatesAndCrates.ClearAll();
            _hud.ClearPopups();
            _sim.EnterMenuPreview(_save);
            _world.ApplyLevelEnvironment(_sim);
        }

        private InputSnapshot GatherInput()
        {
            float axis = 0f;
            bool hasTargetX = false;
            float targetX = _sim.SquadX;
            bool hold = _hud != null && _hud.HoldButtonPressed;
            float aimYaw = 0f;
            float aimPitch = 0f;

#if UNITY_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) axis -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) axis += 1f;
                if (kb.spaceKey.isPressed) hold = true;
            }
            var ptr = Pointer.current;
            if (ptr != null)
            {
                bool down = ptr.press.isPressed;
                Vector2 pos = ptr.position.ReadValue();
                if (down)
                {
                    if (!_dragging)
                    {
                        _dragging = true;
                        _dragLastX = pos.x;
                        _dragLastY = pos.y;
                        _dragStartedOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                        _dragTargetX = _sim.SquadX;
                    }
                    float dx = (pos.x - _dragLastX) / Mathf.Max(1f, Screen.width);
                    float dy = (pos.y - _dragLastY) / Mathf.Max(1f, Screen.height);
                    _dragLastX = pos.x;
                    _dragLastY = pos.y;
                    if (!_dragStartedOnUi)
                    {
                        if (_sim.CameraMode == CameraViewMode.FirstPersonBoss)
                        {
                            aimYaw = dx * 2.1f;
                            aimPitch = dy * 1.6f;
                        }
                        else if (Mathf.Abs(axis) < 0.01f)
                        {
                            _dragTargetX = Mathf.Clamp(_dragTargetX + dx * (GameCatalog.RoadWidth * 1.15f), -GameCatalog.SteerClamp, GameCatalog.SteerClamp);
                            hasTargetX = true;
                            targetX = _dragTargetX;
                        }
                    }
                }
                else
                {
                    _dragging = false;
                    _dragStartedOnUi = false;
                }
            }
#else
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) axis -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) axis += 1f;
            if (Input.GetKey(KeyCode.Space)) hold = true;
            if (Input.GetMouseButton(0))
            {
                Vector3 pos = Input.mousePosition;
                if (!_dragging)
                {
                    _dragging = true;
                    _dragLastX = pos.x;
                    _dragLastY = pos.y;
                    _dragStartedOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                    _dragTargetX = _sim.SquadX;
                }
                float dx = (pos.x - _dragLastX) / Mathf.Max(1f, Screen.width);
                float dy = (pos.y - _dragLastY) / Mathf.Max(1f, Screen.height);
                _dragLastX = pos.x;
                _dragLastY = pos.y;
                if (!_dragStartedOnUi)
                {
                    if (_sim.CameraMode == CameraViewMode.FirstPersonBoss)
                    {
                        aimYaw = dx * 2.1f;
                        aimPitch = dy * 1.6f;
                    }
                    else if (Mathf.Abs(axis) < 0.01f)
                    {
                        _dragTargetX = Mathf.Clamp(_dragTargetX + dx * (GameCatalog.RoadWidth * 1.15f), -GameCatalog.SteerClamp, GameCatalog.SteerClamp);
                        hasTargetX = true;
                        targetX = _dragTargetX;
                    }
                }
            }
            else
            {
                _dragging = false;
                _dragStartedOnUi = false;
            }
#endif

            if (Mathf.Abs(axis) >= 0.01f) hasTargetX = false;

            return new InputSnapshot
            {
                SteerAxis = Mathf.Clamp(axis, -1.5f, 1.5f),
                HasTargetX = hasTargetX,
                TargetX = targetX,
                HoldPressed = hold,
                AimYawOffset = aimYaw,
                AimPitchOffset = aimPitch
            };
        }

        private void HandleUtilityKeys()
        {
#if UNITY_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) TogglePause();
                if (kb.f12Key.wasPressedThisFrame) CaptureScreenshotToPictures();
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
            if (Input.GetKeyDown(KeyCode.F12)) CaptureScreenshotToPictures();
#endif
        }

        private void ApplyGraphicsTier(GraphicsTier tier)
        {
            QualitySettings.SetQualityLevel(Mathf.Clamp((int)tier, 0, Mathf.Max(0, QualitySettings.names.Length - 1)), true);
            if (SunLight != null)
            {
                SunLight.shadows = tier == GraphicsTier.Low ? LightShadows.None : LightShadows.Soft;
            }
        }

        private void LoadSave()
        {
            try
            {
                if (File.Exists(_savePath))
                {
                    _save = SaveData.FromJsonString(File.ReadAllText(_savePath));
                }
            }
            catch
            {
                _save = new SaveData();
            }
        }

        private void SaveDisk()
        {
            try
            {
                File.WriteAllText(_savePath, _save.ToJsonString());
            }
            catch
            {
                // Ignore read-only environments
            }
        }

        private static void CaptureScreenshotToPictures()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Dead Tide");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"DeadTide_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
        }

        private static string ReadCliArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }

        private IEnumerator CaptureShotsTourCoroutine(string dir)
        {
            Directory.CreateDirectory(dir);
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "01-menu-bridge.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            StartPlay();
            yield return new WaitForSecondsRealtime(2.0f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "02-run-gameplay.png"));

            _sim.SpawnBoss(_sim.SquadZ + 22f);
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "03-boss-reveal.png"));

            _save.GoreEnabled = false;
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04-gore-off.png"));

            yield return new WaitForSecondsRealtime(0.4f);
            Application.Quit(0);
        }
    }
}
