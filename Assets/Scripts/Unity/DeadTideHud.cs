using System;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DeadTide.Unity
{
    public sealed class DeadTideHud : MonoBehaviour
    {
        private DeadTideApp _app;
        private Canvas _canvas;
        private GameObject _menuRoot;
        private GameObject _hudRoot;
        private GameObject _pauseRoot;
        private GameObject _resultRoot;
        private GameObject _bossBarRoot;
        private GameObject _crosshairRoot;

        private Text _menuSummaryText;
        private Text _modeBtnText;
        private Text _mapBtnText;
        private Text _weaponBtnText;
        private Text _gfxBtnText;
        private Text _goreBtnText;
        private Text _squadBtnText;
        private Text _fpsBossBtnText;
        private Text _newGameBtnText;
        private readonly Text[] _upgradeTexts = new Text[4];

        private Text _hudTopLeft;
        private Text _hudTopRight;
        private Image _progressFill;
        private Text _powerTimersText;
        private Text _bossNameText;
        private Image _bossHpFill;
        private Text _bannerText;
        private Text _resultTitle;
        private Text _resultSub;

        private float _bannerTimer;
        private bool _confirmNewGame;
        public bool HoldButtonPressed { get; private set; }

        public void Initialize(DeadTideApp app)
        {
            _app = app;
            EnsureEventSystem();
            BuildCanvas();
        }

        public void ShowBanner(string title, string sub, Color col, float duration = 1.8f)
        {
            if (_bannerText == null) return;
            _bannerText.gameObject.SetActive(true);
            _bannerText.text = string.IsNullOrEmpty(sub) ? title : $"{title}\n<size=22>{sub}</size>";
            _bannerText.color = col;
            _bannerTimer = duration;
        }

        public void Refresh(CombatSimulation sim, bool paused)
        {
            if (sim == null) return;

            bool inMenu = sim.Phase == GamePhase.Menu;
            bool inResult = sim.Phase == GamePhase.Victory || sim.Phase == GamePhase.Defeat;
            bool playing = !inMenu && !inResult;

            _menuRoot.SetActive(inMenu);
            _hudRoot.SetActive(playing);
            _pauseRoot.SetActive(playing && paused);
            _resultRoot.SetActive(inResult);

            if (inMenu)
            {
                RefreshMenu(sim.Save);
            }
            else if (playing)
            {
                RefreshInPlayHud(sim);
            }
            else if (inResult)
            {
                _resultTitle.text = sim.Phase == GamePhase.Victory ? "VICTORY!" : "SQUAD LOST";
                _resultTitle.color = sim.Phase == GamePhase.Victory ? new Color(1f, 0.85f, 0.28f) : new Color(1f, 0.35f, 0.32f);
                _resultSub.text = $"Level {sim.Level} · {sim.CurrentMap.Name}\nKills: {sim.Kills}   Coins: +{sim.CoinsEarnedThisRun}";
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && _bannerText != null) _bannerText.gameObject.SetActive(false);
            }
        }

        private void RefreshMenu(SaveData save)
        {
            _menuSummaryText.text = $"COINS: {save.Coins}   ·   LEVEL {save.ActiveLevel} ({(save.SelectedMode == GameMode.LastStand ? "LAST STAND" : "RUN")})";
            _modeBtnText.text = $"MODE: {(save.SelectedMode == GameMode.LastStand ? "LAST STAND" : "RUN CAMPAIGN")}";
            _mapBtnText.text = $"MAP: {(save.SelectedMap == "auto" ? "AUTO ROTATE" : save.SelectedMap.ToUpperInvariant())}";
            _weaponBtnText.text = $"START GUN: {GameCatalog.GetWeapon(save.SelectedWeapon).Name}";
            _gfxBtnText.text = $"GRAPHICS: {save.GraphicsTier.ToString().ToUpperInvariant()}";
            _goreBtnText.text = $"GORE: {(save.GoreEnabled ? "ON" : "OFF (CLEAN)")}";
            _squadBtnText.text = $"SQUAD: {(save.TacticalBlueSquad ? "TACTICAL BLUE" : "CLASSIC OLIVE")}";
            _fpsBossBtnText.text = $"1P BOSS CAM: {(save.FirstPersonBossEnabled ? "ON" : "OFF")}";
            _newGameBtnText.text = _confirmNewGame ? "TAP AGAIN TO RESET" : "NEW GAME";

            string[] names = { "FIREPOWER +20%", "FIRE RATE +10%", "RECRUITS +1", "SCAVENGER +25%" };
            for (int i = 0; i < 4; i++)
            {
                UpgradeId id = (UpgradeId)i;
                int rank = save.GetUpgradeRank(id);
                int cost = GameCatalog.UpgradeCost(id, rank);
                _upgradeTexts[i].text = $"{names[i]} (Lv.{rank})\n{cost} COINS";
            }
        }

        private void RefreshInPlayHud(CombatSimulation sim)
        {
            _hudTopLeft.text = $"LV {sim.Level} · {sim.CurrentMap.ShortName}\nSQUAD: {sim.Soldiers.Count}   [{GameCatalog.GetWeapon(sim.ActiveWeapon).Name}]";
            _hudTopRight.text = $"KILLS: {sim.Kills}\nCOINS: {sim.Save.Coins + sim.CoinsEarnedThisRun}";
            _progressFill.fillAmount = sim.ProgressNormalized;

            var sb = new System.Text.StringBuilder();
            foreach (var kv in sim.ActivePowers)
            {
                PowerUpDef def = GameCatalog.GetPowerUp(kv.Key);
                sb.Append($"{def.ShortLabel} {Mathf.CeilToInt(kv.Value)}s  ");
            }
            _powerTimersText.text = sb.ToString();

            bool showBoss = sim.Boss != null && !sim.Boss.IsDying && (sim.Phase == GamePhase.BossIntro || sim.Phase == GamePhase.BossFight);
            _bossBarRoot.SetActive(showBoss);
            if (showBoss)
            {
                _bossNameText.text = sim.CurrentBossDef.Name + (sim.Boss.IsHopping ? " (HOPPING!)" : "");
                _bossHpFill.fillAmount = Mathf.Clamp01(sim.Boss.Hp / Mathf.Max(1f, sim.Boss.MaxHp));
            }
            _crosshairRoot.SetActive(sim.CameraMode == CameraViewMode.FirstPersonBoss && showBoss);
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if UNITY_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildCanvas()
        {
            var cGo = new GameObject("DeadTideCanvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            BuildMenuPanel(cGo.transform);
            BuildInPlayHud(cGo.transform);
            BuildPausePanel(cGo.transform);
            BuildResultPanel(cGo.transform);

            _bannerText = CreateText(cGo.transform, "Banner", "", 44, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f),
                new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.78f));
            _bannerText.gameObject.SetActive(false);
        }

        private void BuildMenuPanel(Transform parent)
        {
            _menuRoot = CreatePanel(parent, "MenuRoot", new Color(0.05f, 0.07f, 0.12f, 0.78f));
            CreateText(_menuRoot.transform, "Title", "DEAD TIDE", 86, TextAnchor.MiddleCenter, new Color(0.98f, 0.32f, 0.22f),
                new Vector2(0.08f, 0.83f), new Vector2(0.92f, 0.94f));
            _menuSummaryText = CreateText(_menuRoot.transform, "Summary", "", 30, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.08f, 0.77f), new Vector2(0.92f, 0.83f));

            CreateButton(_menuRoot.transform, "PlayBtn", "PLAY", new Color(0.16f, 0.48f, 0.95f),
                new Vector2(0.18f, 0.65f), new Vector2(0.82f, 0.74f), 44, () => { _confirmNewGame = false; _app.StartPlay(); });

            CreateButton(_menuRoot.transform, "ModeBtn", "MODE", new Color(0.18f, 0.24f, 0.36f),
                new Vector2(0.08f, 0.57f), new Vector2(0.49f, 0.63f), 22, () => _app.CycleMode(), out _modeBtnText);
            CreateButton(_menuRoot.transform, "MapBtn", "MAP", new Color(0.18f, 0.24f, 0.36f),
                new Vector2(0.51f, 0.57f), new Vector2(0.92f, 0.63f), 22, () => _app.CycleMap(), out _mapBtnText);

            CreateButton(_menuRoot.transform, "WeaponBtn", "WEAPON", new Color(0.18f, 0.24f, 0.36f),
                new Vector2(0.08f, 0.50f), new Vector2(0.49f, 0.56f), 22, () => _app.CycleWeapon(), out _weaponBtnText);
            CreateButton(_menuRoot.transform, "GfxBtn", "GRAPHICS", new Color(0.18f, 0.24f, 0.36f),
                new Vector2(0.51f, 0.50f), new Vector2(0.92f, 0.56f), 22, () => _app.CycleGraphicsTier(), out _gfxBtnText);

            CreateButton(_menuRoot.transform, "GoreBtn", "GORE", new Color(0.32f, 0.14f, 0.16f),
                new Vector2(0.08f, 0.43f), new Vector2(0.49f, 0.49f), 22, () => _app.ToggleGore(), out _goreBtnText);
            CreateButton(_menuRoot.transform, "SquadBtn", "SQUAD", new Color(0.14f, 0.28f, 0.52f),
                new Vector2(0.51f, 0.43f), new Vector2(0.92f, 0.49f), 22, () => _app.ToggleSquadStyle(), out _squadBtnText);

            CreateButton(_menuRoot.transform, "FpsBtn", "1P BOSS", new Color(0.18f, 0.24f, 0.36f),
                new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.42f), 22, () => _app.ToggleFirstPersonBoss(), out _fpsBossBtnText);

            // Armory upgrades grid
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = (i % 2 == 0) ? 0.08f : 0.51f;
                float y0 = (i < 2) ? 0.24f : 0.15f;
                CreateButton(_menuRoot.transform, $"Up_{i}", "UPGRADE", new Color(0.22f, 0.28f, 0.22f),
                    new Vector2(x0, y0), new Vector2(x0 + 0.41f, y0 + 0.08f), 20, () => _app.BuyUpgrade((UpgradeId)idx), out _upgradeTexts[i]);
            }

            CreateButton(_menuRoot.transform, "NewGameBtn", "NEW GAME", new Color(0.35f, 0.15f, 0.15f),
                new Vector2(0.28f, 0.06f), new Vector2(0.72f, 0.12f), 22, () =>
                {
                    if (_confirmNewGame) { _confirmNewGame = false; _app.ResetProgress(); }
                    else _confirmNewGame = true;
                }, out _newGameBtnText);
        }

        private void BuildInPlayHud(Transform parent)
        {
            _hudRoot = new GameObject("HudRoot");
            _hudRoot.transform.SetParent(parent, false);
            StretchFull(_hudRoot.AddComponent<RectTransform>());

            _hudTopLeft = CreateText(_hudRoot.transform, "TopLeft", "", 26, TextAnchor.UpperLeft, Color.white,
                new Vector2(0.04f, 0.88f), new Vector2(0.55f, 0.97f));
            _hudTopRight = CreateText(_hudRoot.transform, "TopRight", "", 26, TextAnchor.UpperRight, new Color(1f, 0.86f, 0.35f),
                new Vector2(0.55f, 0.88f), new Vector2(0.84f, 0.97f));

            CreateButton(_hudRoot.transform, "PauseBtn", "II", new Color(0.12f, 0.16f, 0.24f, 0.8f),
                new Vector2(0.86f, 0.90f), new Vector2(0.96f, 0.97f), 28, () => _app.TogglePause());

            // Progress bar
            var barBg = CreatePanel(_hudRoot.transform, "ProgressBg", new Color(0.1f, 0.12f, 0.18f, 0.8f));
            SetAnchors(barBg.GetComponent<RectTransform>(), new Vector2(0.15f, 0.855f), new Vector2(0.85f, 0.875f));
            var fillGo = new GameObject("ProgressFill");
            fillGo.transform.SetParent(barBg.transform, false);
            StretchFull(fillGo.AddComponent<RectTransform>());
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.color = new Color(0.24f, 0.65f, 1f);
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;

            _powerTimersText = CreateText(_hudRoot.transform, "PowerTimers", "", 22, TextAnchor.UpperCenter, new Color(0.9f, 0.95f, 1f),
                new Vector2(0.08f, 0.79f), new Vector2(0.92f, 0.845f));

            // Boss bar
            _bossBarRoot = CreatePanel(_hudRoot.transform, "BossBar", new Color(0.15f, 0.05f, 0.05f, 0.85f));
            SetAnchors(_bossBarRoot.GetComponent<RectTransform>(), new Vector2(0.14f, 0.73f), new Vector2(0.86f, 0.785f));
            var bFill = new GameObject("BossHpFill");
            bFill.transform.SetParent(_bossBarRoot.transform, false);
            StretchFull(bFill.AddComponent<RectTransform>());
            _bossHpFill = bFill.AddComponent<Image>();
            _bossHpFill.color = new Color(0.95f, 0.22f, 0.16f);
            _bossHpFill.type = Image.Type.Filled;
            _bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            _bossNameText = CreateText(_bossBarRoot.transform, "BossName", "BOSS", 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            _bossBarRoot.SetActive(false);

            // HOLD button (bottom left)
            GameObject holdBtn = CreateButton(_hudRoot.transform, "HoldBtn", "HOLD", new Color(0.85f, 0.45f, 0.14f, 0.85f),
                new Vector2(0.04f, 0.05f), new Vector2(0.26f, 0.12f), 26, () => { });
            var trig = holdBtn.AddComponent<EventTrigger>();
            AddPointerEvent(trig, EventTriggerType.PointerDown, () => HoldButtonPressed = true);
            AddPointerEvent(trig, EventTriggerType.PointerUp, () => HoldButtonPressed = false);
            AddPointerEvent(trig, EventTriggerType.PointerExit, () => HoldButtonPressed = false);

            // First-person aim reticle
            _crosshairRoot = CreatePanel(_hudRoot.transform, "Crosshair", new Color(1f, 0.92f, 0.45f, 0.9f));
            SetAnchors(_crosshairRoot.GetComponent<RectTransform>(), new Vector2(0.495f, 0.495f), new Vector2(0.505f, 0.505f));
            _crosshairRoot.SetActive(false);
        }

        private void BuildPausePanel(Transform parent)
        {
            _pauseRoot = CreatePanel(parent, "PauseRoot", new Color(0.04f, 0.06f, 0.10f, 0.86f));
            CreateText(_pauseRoot.transform, "PauseTitle", "PAUSED", 60, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.15f, 0.65f), new Vector2(0.85f, 0.78f));
            CreateButton(_pauseRoot.transform, "ResumeBtn", "RESUME", new Color(0.16f, 0.52f, 0.95f),
                new Vector2(0.24f, 0.50f), new Vector2(0.76f, 0.59f), 32, () => _app.TogglePause());
            CreateButton(_pauseRoot.transform, "PauseGoreBtn", "TOGGLE GORE", new Color(0.32f, 0.18f, 0.2f),
                new Vector2(0.24f, 0.39f), new Vector2(0.76f, 0.47f), 26, () => _app.ToggleGore());
            CreateButton(_pauseRoot.transform, "QuitBtn", "MENU", new Color(0.24f, 0.24f, 0.30f),
                new Vector2(0.24f, 0.28f), new Vector2(0.76f, 0.36f), 28, () => _app.ReturnToMenu());
            _pauseRoot.SetActive(false);
        }

        private void BuildResultPanel(Transform parent)
        {
            _resultRoot = CreatePanel(parent, "ResultRoot", new Color(0.04f, 0.06f, 0.10f, 0.88f));
            _resultTitle = CreateText(_resultRoot.transform, "ResultTitle", "VICTORY!", 66, TextAnchor.MiddleCenter, Color.yellow,
                new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.78f));
            _resultSub = CreateText(_resultRoot.transform, "ResultSub", "", 30, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.1f, 0.48f), new Vector2(0.9f, 0.60f));
            CreateButton(_resultRoot.transform, "NextBtn", "CONTINUE", new Color(0.16f, 0.54f, 0.95f),
                new Vector2(0.22f, 0.34f), new Vector2(0.78f, 0.43f), 32, () => _app.StartPlay());
            CreateButton(_resultRoot.transform, "ResultMenuBtn", "ARMORY & MENU", new Color(0.22f, 0.26f, 0.34f),
                new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.31f), 26, () => _app.ReturnToMenu());
            _resultRoot.SetActive(false);
        }

        private static GameObject CreatePanel(Transform parent, string name, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            StretchFull(go.AddComponent<RectTransform>());
            var img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string txt, int fontSize, TextAnchor align, Color col, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetAnchors(go.AddComponent<RectTransform>(), min, max);
            Text t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = txt;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = col;
            t.supportRichText = true;
            return t;
        }

        private static GameObject CreateButton(Transform parent, string name, string label, Color bg, Vector2 min, Vector2 max, int fontSize, Action onClick)
        {
            return CreateButton(parent, name, label, bg, min, max, fontSize, onClick, out _);
        }

        private static GameObject CreateButton(Transform parent, string name, string label, Color bg, Vector2 min, Vector2 max, int fontSize, Action onClick, out Text labelOut)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetAnchors(go.AddComponent<RectTransform>(), min, max);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            labelOut = CreateText(go.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            return go;
        }

        private static void AddPointerEvent(EventTrigger trig, EventTriggerType type, Action cb)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => cb?.Invoke());
            trig.triggers.Add(entry);
        }

        private static void StretchFull(RectTransform rt) => SetAnchors(rt, Vector2.zero, Vector2.one);

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
