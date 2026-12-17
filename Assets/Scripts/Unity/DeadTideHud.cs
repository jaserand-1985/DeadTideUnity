using System;
using System.Collections.Generic;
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
        private sealed class FloatingPopup
        {
            public RectTransform Rt;
            public Text Label;
            public Vector3 WorldPos;
            public Color BaseColor;
            public float Age;
            public float BaseScale;
            public bool Active;
        }

        private DeadTideApp _app;
        private Camera _viewCam;
        private Canvas _canvas;
        private RectTransform _canvasRt;

        private GameObject _menuRoot;
        private GameObject _hudRoot;
        private GameObject _pauseRoot;
        private GameObject _resultRoot;
        private GameObject _bossBarRoot;
        private GameObject _crosshairRoot;
        private GameObject _comboBadgeGo;
        private RectTransform _squadBadgeRt;
        private Text _squadBadgeText;
        private Text _comboBadgeText;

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

        private readonly List<FloatingPopup> _floatingPool = new List<FloatingPopup>(16);
        private Sprite _whiteSprite;
        private Sprite _roundedSprite;
        private float _bannerTimer;
        private float _squadBadgePunch;
        private int _lastSquadCount = -1;
        private bool _confirmNewGame;
        public bool HoldButtonPressed { get; private set; }

        public void Initialize(DeadTideApp app, Camera viewCam)
        {
            _app = app;
            _viewCam = viewCam != null ? viewCam : Camera.main;
            EnsureEventSystem();
            BuildCanvas();
        }

        private void OnDestroy()
        {
            if (_whiteSprite != null)
            {
                if (_whiteSprite.texture != null) Destroy(_whiteSprite.texture);
                Destroy(_whiteSprite);
            }
            if (_roundedSprite != null)
            {
                if (_roundedSprite.texture != null) Destroy(_roundedSprite.texture);
                Destroy(_roundedSprite);
            }
        }

        public void ShowBanner(string title, string sub, Color col, float duration = 1.8f)
        {
            if (_bannerText == null) return;
            _bannerText.gameObject.SetActive(true);
            _bannerText.text = string.IsNullOrEmpty(sub) ? title : $"{title}\n<size=24>{sub}</size>";
            _bannerText.color = col;
            _bannerTimer = duration;
        }

        public void SpawnFloatingText(Vector3 worldPos, string text, Color col, float scale = 1f)
        {
            if (string.IsNullOrEmpty(text) || _floatingPool.Count == 0) return;
            FloatingPopup slot = null;
            float oldest = -1f;
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                if (!_floatingPool[i].Active) { slot = _floatingPool[i]; break; }
                if (_floatingPool[i].Age > oldest) { oldest = _floatingPool[i].Age; slot = _floatingPool[i]; }
            }
            if (slot == null) return;
            slot.Active = true;
            slot.Age = 0f;
            slot.WorldPos = worldPos;
            slot.BaseColor = col;
            slot.BaseScale = scale;
            slot.Label.text = text;
            slot.Label.color = col;
            slot.Rt.gameObject.SetActive(true);
        }

        public void ClearPopups()
        {
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                _floatingPool[i].Active = false;
                _floatingPool[i].Rt.gameObject.SetActive(false);
            }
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
                if (_squadBadgeRt != null) _squadBadgeRt.gameObject.SetActive(false);
            }
            else if (playing)
            {
                RefreshInPlayHud(sim);
                UpdateSquadBadge(sim);
                UpdateFloatingPopups(Time.unscaledDeltaTime);
            }
            else if (inResult)
            {
                _resultTitle.text = sim.Phase == GamePhase.Victory ? "VICTORY!" : "SQUAD LOST";
                _resultTitle.color = sim.Phase == GamePhase.Victory ? new Color(1f, 0.85f, 0.28f) : new Color(1f, 0.35f, 0.32f);
                _resultSub.text = $"Level {sim.Level} · {sim.CurrentMap.Name}\nKills: {sim.Kills}   Peak Squad: {sim.PeakSquadCount}   Coins: +{sim.CoinsEarnedThisRun}";
                if (_squadBadgeRt != null) _squadBadgeRt.gameObject.SetActive(false);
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

            bool showCombo = sim.KillCombo >= 10;
            if (_comboBadgeGo != null)
            {
                _comboBadgeGo.SetActive(showCombo);
                if (showCombo) _comboBadgeText.text = $"{sim.KillCombo}x COMBO";
            }

            bool showBoss = sim.Boss != null && !sim.Boss.IsDying && (sim.Phase == GamePhase.BossIntro || sim.Phase == GamePhase.BossFight);
            _bossBarRoot.SetActive(showBoss);
            if (showBoss)
            {
                string bossLabel = sim.CurrentBossDef.Name + (sim.Boss.IsHopping ? " (HOPPING!)" : "");
                _bossNameText.text = $"{bossLabel} · {Mathf.Max(0, Mathf.CeilToInt(sim.Boss.Hp))} / {Mathf.CeilToInt(sim.Boss.MaxHp)}";
                _bossHpFill.fillAmount = Mathf.Clamp01(sim.Boss.Hp / Mathf.Max(1f, sim.Boss.MaxHp));
            }
            _crosshairRoot.SetActive(sim.CameraMode == CameraViewMode.FirstPersonBoss && showBoss);
        }

        private void UpdateSquadBadge(CombatSimulation sim)
        {
            if (_squadBadgeRt == null || _viewCam == null) return;
            bool visible = sim.Soldiers.Count > 0 && sim.CameraMode != CameraViewMode.FirstPersonBoss;
            _squadBadgeRt.gameObject.SetActive(visible);
            if (!visible) return;

            if (sim.Soldiers.Count != _lastSquadCount)
            {
                _lastSquadCount = sim.Soldiers.Count;
                _squadBadgePunch = 0.35f;
            }
            _squadBadgePunch = Mathf.Max(0f, _squadBadgePunch - Time.unscaledDeltaTime * 2.2f);
            float sc = 1f + _squadBadgePunch;
            _squadBadgeRt.localScale = Vector3.one * sc;
            _squadBadgeText.text = $"x{sim.Soldiers.Count}";

            Vector3 worldAnchor = new Vector3(sim.SquadX, 2.75f, sim.SquadZ + sim.SquadRadius * 0.35f);
            Vector3 screenPt = _viewCam.WorldToScreenPoint(worldAnchor);
            if (screenPt.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, screenPt, null, out Vector2 localPt))
            {
                _squadBadgeRt.anchoredPosition = localPt;
            }
        }

        private void UpdateFloatingPopups(float dt)
        {
            if (_viewCam == null) return;
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                FloatingPopup p = _floatingPool[i];
                if (!p.Active) continue;
                p.Age += dt;
                float norm = p.Age / 1.05f;
                if (norm >= 1f)
                {
                    p.Active = false;
                    p.Rt.gameObject.SetActive(false);
                    continue;
                }

                Vector3 worldP = p.WorldPos + Vector3.up * (norm * 2.4f);
                Vector3 sp = _viewCam.WorldToScreenPoint(worldP);
                if (sp.z <= 0f)
                {
                    p.Rt.gameObject.SetActive(false);
                    continue;
                }
                p.Rt.gameObject.SetActive(true);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, sp, null, out Vector2 lp))
                {
                    p.Rt.anchoredPosition = lp;
                }
                float pop = norm < 0.16f ? Mathf.Lerp(0.6f, 1.2f, norm / 0.16f) : Mathf.Lerp(1.2f, 1.0f, (norm - 0.16f) / 0.84f);
                p.Rt.localScale = Vector3.one * (p.BaseScale * pop);
                Color c = p.BaseColor;
                c.a = Mathf.Clamp01(1f - Mathf.Max(0f, (norm - 0.45f) / 0.55f));
                p.Label.color = c;
            }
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
            _whiteSprite = CreateWhiteSprite();
            _roundedSprite = CreateRoundedRectSprite();

            var cGo = new GameObject("DeadTideCanvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _canvasRt = cGo.GetComponent<RectTransform>();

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
                new Vector2(0.08f, 0.64f), new Vector2(0.92f, 0.80f), withOutline: true);
            _bannerText.gameObject.SetActive(false);
        }

        private void BuildMenuPanel(Transform parent)
        {
            // Transparent full-screen container so the sunlit Bridge battle diorama gleams in the upper 54%!
            _menuRoot = new GameObject("MenuRoot");
            _menuRoot.transform.SetParent(parent, false);
            StretchFull(_menuRoot.AddComponent<RectTransform>());

            Text title = CreateText(_menuRoot.transform, "Title", "DEAD TIDE", 86, TextAnchor.MiddleCenter, new Color(1.0f, 0.34f, 0.22f),
                new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.965f), withOutline: true);
            title.fontStyle = FontStyle.Bold;

            _menuSummaryText = CreateText(_menuRoot.transform, "Summary", "", 27, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.06f, 0.805f), new Vector2(0.94f, 0.855f), withOutline: true);

            // Sleek dark-glass control deck occupying the lower half
            GameObject deck = CreatePanel(_menuRoot.transform, "MenuDeck", new Color(0.04f, 0.06f, 0.11f, 0.84f), rounded: true);
            SetAnchors(deck.GetComponent<RectTransform>(), new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.455f));

            CreateButton(deck.transform, "PlayBtn", "PLAY", new Color(0.14f, 0.50f, 0.96f),
                new Vector2(0.14f, 0.78f), new Vector2(0.86f, 0.96f), 42, () => { _confirmNewGame = false; _app.StartPlay(); });

            CreateButton(deck.transform, "ModeBtn", "MODE", new Color(0.16f, 0.22f, 0.34f),
                new Vector2(0.03f, 0.64f), new Vector2(0.49f, 0.755f), 20, () => _app.CycleMode(), out _modeBtnText);
            CreateButton(deck.transform, "MapBtn", "MAP", new Color(0.16f, 0.22f, 0.34f),
                new Vector2(0.51f, 0.64f), new Vector2(0.97f, 0.755f), 20, () => _app.CycleMap(), out _mapBtnText);

            CreateButton(deck.transform, "WeaponBtn", "WEAPON", new Color(0.16f, 0.22f, 0.34f),
                new Vector2(0.03f, 0.51f), new Vector2(0.49f, 0.625f), 20, () => _app.CycleWeapon(), out _weaponBtnText);
            CreateButton(deck.transform, "GfxBtn", "GRAPHICS", new Color(0.16f, 0.22f, 0.34f),
                new Vector2(0.51f, 0.51f), new Vector2(0.97f, 0.625f), 20, () => _app.CycleGraphicsTier(), out _gfxBtnText);

            CreateButton(deck.transform, "GoreBtn", "GORE", new Color(0.32f, 0.14f, 0.16f),
                new Vector2(0.03f, 0.38f), new Vector2(0.49f, 0.495f), 20, () => _app.ToggleGore(), out _goreBtnText);
            CreateButton(deck.transform, "SquadBtn", "SQUAD", new Color(0.14f, 0.28f, 0.52f),
                new Vector2(0.51f, 0.38f), new Vector2(0.97f, 0.495f), 20, () => _app.ToggleSquadStyle(), out _squadBtnText);

            CreateButton(deck.transform, "FpsBtn", "1P BOSS", new Color(0.16f, 0.22f, 0.34f),
                new Vector2(0.03f, 0.265f), new Vector2(0.65f, 0.365f), 19, () => _app.ToggleFirstPersonBoss(), out _fpsBossBtnText);
            CreateButton(deck.transform, "NewGameBtn", "NEW GAME", new Color(0.36f, 0.14f, 0.14f),
                new Vector2(0.67f, 0.265f), new Vector2(0.97f, 0.365f), 19, () =>
                {
                    if (_confirmNewGame) { _confirmNewGame = false; _app.ResetProgress(); }
                    else _confirmNewGame = true;
                }, out _newGameBtnText);

            // 2x2 Armory Upgrades grid
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = (i % 2 == 0) ? 0.03f : 0.51f;
                float y0 = (i < 2) ? 0.135f : 0.02f;
                CreateButton(deck.transform, $"Up_{i}", "UPGRADE", new Color(0.20f, 0.27f, 0.20f),
                    new Vector2(x0, y0), new Vector2(x0 + 0.46f, y0 + 0.105f), 18, () => _app.BuyUpgrade((UpgradeId)idx), out _upgradeTexts[i]);
            }
        }

        private void BuildInPlayHud(Transform parent)
        {
            _hudRoot = new GameObject("HudRoot");
            _hudRoot.transform.SetParent(parent, false);
            StretchFull(_hudRoot.AddComponent<RectTransform>());

            _hudTopLeft = CreateText(_hudRoot.transform, "TopLeft", "", 26, TextAnchor.UpperLeft, Color.white,
                new Vector2(0.04f, 0.88f), new Vector2(0.55f, 0.97f), withOutline: true);
            _hudTopRight = CreateText(_hudRoot.transform, "TopRight", "", 26, TextAnchor.UpperRight, new Color(1f, 0.86f, 0.35f),
                new Vector2(0.55f, 0.88f), new Vector2(0.84f, 0.97f), withOutline: true);

            CreateButton(_hudRoot.transform, "PauseBtn", "II", new Color(0.12f, 0.16f, 0.24f, 0.85f),
                new Vector2(0.86f, 0.90f), new Vector2(0.96f, 0.97f), 28, () => _app.TogglePause());

            var barBg = CreatePanel(_hudRoot.transform, "ProgressBg", new Color(0.08f, 0.10f, 0.16f, 0.85f), rounded: true);
            SetAnchors(barBg.GetComponent<RectTransform>(), new Vector2(0.14f, 0.855f), new Vector2(0.86f, 0.875f));
            var fillGo = new GameObject("ProgressFill");
            fillGo.transform.SetParent(barBg.transform, false);
            StretchFull(fillGo.AddComponent<RectTransform>());
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.sprite = _whiteSprite;
            _progressFill.color = new Color(0.22f, 0.68f, 1f);
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;

            _powerTimersText = CreateText(_hudRoot.transform, "PowerTimers", "", 22, TextAnchor.UpperCenter, new Color(0.92f, 0.96f, 1f),
                new Vector2(0.06f, 0.795f), new Vector2(0.94f, 0.848f), withOutline: true);

            // Kill combo badge
            _comboBadgeGo = CreatePanel(_hudRoot.transform, "ComboBadge", new Color(0.85f, 0.35f, 0.08f, 0.88f), rounded: true);
            SetAnchors(_comboBadgeGo.GetComponent<RectTransform>(), new Vector2(0.68f, 0.74f), new Vector2(0.96f, 0.79f));
            _comboBadgeText = CreateText(_comboBadgeGo.transform, "ComboTxt", "", 24, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.4f), Vector2.zero, Vector2.one, withOutline: true);
            _comboBadgeGo.SetActive(false);

            // Boss bar
            _bossBarRoot = CreatePanel(_hudRoot.transform, "BossBar", new Color(0.15f, 0.05f, 0.05f, 0.88f), rounded: true);
            SetAnchors(_bossBarRoot.GetComponent<RectTransform>(), new Vector2(0.14f, 0.73f), new Vector2(0.86f, 0.785f));
            var bFill = new GameObject("BossHpFill");
            bFill.transform.SetParent(_bossBarRoot.transform, false);
            StretchFull(bFill.AddComponent<RectTransform>());
            _bossHpFill = bFill.AddComponent<Image>();
            _bossHpFill.sprite = _whiteSprite;
            _bossHpFill.color = new Color(0.96f, 0.22f, 0.14f);
            _bossHpFill.type = Image.Type.Filled;
            _bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            _bossNameText = CreateText(_bossBarRoot.transform, "BossName", "BOSS", 22, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, withOutline: true);
            _bossBarRoot.SetActive(false);

            // Floating world-tracked Squad Count Pill Badge
            GameObject badge = new GameObject("SquadBadge");
            badge.transform.SetParent(_hudRoot.transform, false);
            _squadBadgeRt = badge.AddComponent<RectTransform>();
            _squadBadgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            _squadBadgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            _squadBadgeRt.sizeDelta = new Vector2(138f, 52f);
            var badgeImg = badge.AddComponent<Image>();
            badgeImg.sprite = _roundedSprite;
            badgeImg.type = Image.Type.Sliced;
            badgeImg.color = new Color(0.10f, 0.44f, 0.96f, 0.92f);
            var badgeOutline = badge.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0.75f, 0.92f, 1f, 0.9f);
            badgeOutline.effectDistance = new Vector2(2f, -2f);
            _squadBadgeText = CreateText(badge.transform, "Count", "x8", 32, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, withOutline: true);
            badge.SetActive(false);

            // Pooled floating combat popups (+24, BOOM!, 50x MASSACRE!)
            for (int i = 0; i < 16; i++)
            {
                var pGo = new GameObject($"Popup_{i}");
                pGo.transform.SetParent(_hudRoot.transform, false);
                RectTransform pRt = pGo.AddComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.sizeDelta = new Vector2(360f, 80f);
                Text pt = pGo.AddComponent<Text>();
                pt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                pt.fontSize = 36;
                pt.fontStyle = FontStyle.Bold;
                pt.alignment = TextAnchor.MiddleCenter;
                pt.horizontalOverflow = HorizontalWrapMode.Overflow;
                pt.verticalOverflow = VerticalWrapMode.Overflow;
                var po = pGo.AddComponent<Outline>();
                po.effectColor = new Color(0f, 0f, 0f, 0.95f);
                po.effectDistance = new Vector2(3f, -3f);
                pGo.SetActive(false);
                _floatingPool.Add(new FloatingPopup { Rt = pRt, Label = pt });
            }

            // HOLD button (bottom left)
            GameObject holdBtn = CreateButton(_hudRoot.transform, "HoldBtn", "HOLD", new Color(0.85f, 0.45f, 0.14f, 0.88f),
                new Vector2(0.04f, 0.05f), new Vector2(0.26f, 0.12f), 26, () => { });
            var trig = holdBtn.AddComponent<EventTrigger>();
            AddPointerEvent(trig, EventTriggerType.PointerDown, () => HoldButtonPressed = true);
            AddPointerEvent(trig, EventTriggerType.PointerUp, () => HoldButtonPressed = false);
            AddPointerEvent(trig, EventTriggerType.PointerExit, () => HoldButtonPressed = false);

            // First-person aim reticle
            _crosshairRoot = CreatePanel(_hudRoot.transform, "Crosshair", new Color(1f, 0.92f, 0.45f, 0.9f), rounded: false);
            SetAnchors(_crosshairRoot.GetComponent<RectTransform>(), new Vector2(0.495f, 0.495f), new Vector2(0.505f, 0.505f));
            _crosshairRoot.SetActive(false);
        }

        private void BuildPausePanel(Transform parent)
        {
            _pauseRoot = CreatePanel(parent, "PauseRoot", new Color(0.04f, 0.06f, 0.10f, 0.86f), rounded: false);
            CreateText(_pauseRoot.transform, "PauseTitle", "PAUSED", 60, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.15f, 0.65f), new Vector2(0.85f, 0.78f), withOutline: true);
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
            _resultRoot = CreatePanel(parent, "ResultRoot", new Color(0.04f, 0.06f, 0.10f, 0.88f), rounded: false);
            _resultTitle = CreateText(_resultRoot.transform, "ResultTitle", "VICTORY!", 66, TextAnchor.MiddleCenter, Color.yellow,
                new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.78f), withOutline: true);
            _resultSub = CreateText(_resultRoot.transform, "ResultSub", "", 30, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.08f, 0.46f), new Vector2(0.92f, 0.60f), withOutline: true);
            CreateButton(_resultRoot.transform, "NextBtn", "CONTINUE", new Color(0.16f, 0.54f, 0.95f),
                new Vector2(0.22f, 0.34f), new Vector2(0.78f, 0.43f), 32, () => _app.StartPlay());
            CreateButton(_resultRoot.transform, "ResultMenuBtn", "ARMORY & MENU", new Color(0.22f, 0.26f, 0.34f),
                new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.31f), 26, () => _app.ReturnToMenu());
            _resultRoot.SetActive(false);
        }

        private GameObject CreatePanel(Transform parent, string name, Color col, bool rounded = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            StretchFull(go.AddComponent<RectTransform>());
            var img = go.AddComponent<Image>();
            img.color = col;
            if (rounded && _roundedSprite != null)
            {
                img.sprite = _roundedSprite;
                img.type = Image.Type.Sliced;
            }
            return go;
        }

        private static Text CreateText(Transform parent, string name, string txt, int fontSize, TextAnchor align, Color col, Vector2 min, Vector2 max, bool withOutline = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetAnchors(go.AddComponent<RectTransform>(), min, max);
            Text t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = txt;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = col;
            t.supportRichText = true;
            if (withOutline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.92f);
                ol.effectDistance = new Vector2(2.5f, -2.5f);
            }
            return t;
        }

        private GameObject CreateButton(Transform parent, string name, string label, Color bg, Vector2 min, Vector2 max, int fontSize, Action onClick)
        {
            return CreateButton(parent, name, label, bg, min, max, fontSize, onClick, out _);
        }

        private GameObject CreateButton(Transform parent, string name, string label, Color bg, Vector2 min, Vector2 max, int fontSize, Action onClick, out Text labelOut)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetAnchors(go.AddComponent<RectTransform>(), min, max);
            var img = go.AddComponent<Image>();
            if (_roundedSprite != null)
            {
                img.sprite = _roundedSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            labelOut = CreateText(go.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, withOutline: true);
            return go;
        }

        private static Sprite CreateWhiteSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRoundedRectSprite()
        {
            const int size = 32;
            const float radius = 9f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float half = size * 0.5f;
            float inner = half - radius;
            for (int y = 0; y < size; y++)
            {
                float cy = Mathf.Max(0f, Mathf.Abs((y + 0.5f) - half) - inner);
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Max(0f, Mathf.Abs((x + 0.5f) - half) - inner);
                    float dist = Mathf.Sqrt(cx * cx + cy * cy) - radius;
                    float a = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10f, 10f, 10f, 10f));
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
