using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Jobs;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.UI
{
    public class BurnerPhoneUI : MonoBehaviour
    {
        private enum PhoneViewMode
        {
            Home,
            Messages,
            Map,
            Skills,
            Stats,
            Crew,
            Jobs,
            Settings
        }

        private static readonly PhoneAppTab[] TabOrder =
        {
            PhoneAppTab.Messages, PhoneAppTab.Map, PhoneAppTab.Skills, PhoneAppTab.Stats, PhoneAppTab.Crew
        };

        [SerializeField] private GameObject panel;
        [SerializeField] private Text headerText;
        [SerializeField] private Text contentText;
        [SerializeField] private Text badgeText;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private ValetDriveController valetController;
        [SerializeField] private WindshieldCleaner cleaner;
        [SerializeField] private ParkingGuideController parkingGuideController;
        [SerializeField] private ProgressionRuntime progressionRuntime;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Button unlockButton;

        private bool _subscribed;
        private bool _stateConfigured;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private int _selectedSkillIndex;

        private bool _phoneShellBuilt;
        private PhoneViewMode _viewMode = PhoneViewMode.Home;
        private SkillBranch _skillBranchFilter = SkillBranch.LaburoYChamuyo;
        private string _expandedBarrio = "urbano";
        private string _expandedWorkerId = string.Empty;
        private string _settingsFeedback = string.Empty;
        private float _statusRefreshTimer;

        private Text _statusTimeText;
        private Text _statusRightText;
        private Text _homeClockText;
        private Text _homeDateText;
        private Image _screenBackdropImage;
        private GameObject _appHeaderBar;
        private Text _appTitleText;
        private RectTransform _screenContent;
        private ScrollRect _screenScroll;

        public BurnerPhoneState State { get; private set; } = new BurnerPhoneState();
        public Text ContentText => contentText;
        public int SelectedSkillIndex => _selectedSkillIndex;

        private void Awake()
        {
            BindSharedPhoneStateIfUnconfigured();
        }

        private void BindSharedPhoneStateIfUnconfigured()
        {
            if (_stateConfigured) return;
            var bootstrap = FindAnyObjectByType<GameBootstrap>(FindObjectsInactive.Include);
            if (bootstrap != null)
            {
                State = bootstrap.GetOrCreatePhoneState();
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            if (State.IsOpen)
            {
                ClosePhone();
            }
            UnsubscribeEvents();
        }

        private void Start()
        {
            WireButtons();
            SubscribeEvents();
            RefreshView();
        }

        private void WireButtons()
        {
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length && i < TabOrder.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    var tab = TabOrder[i];
                    tabButtons[i].onClick.RemoveAllListeners();
                    tabButtons[i].onClick.AddListener(() => SelectTab(tab));
                }
            }
            if (unlockButton != null)
            {
                unlockButton.onClick.RemoveAllListeners();
                unlockButton.onClick.AddListener(() => UnlockSelectedSkill());
            }
        }

        public void Configure(
            BurnerPhoneState state,
            FirstPersonController player,
            ValetDriveController valet,
            WindshieldCleaner cleanerController,
            ProgressionRuntime progression,
            GameObject phonePanel,
            Text header,
            Text content,
            Text badge = null,
            Button[] tabButtons = null,
            Button unlockButton = null)
        {
            if (state != null)
            {
                State = state;
                _stateConfigured = true;
            }
            playerController = player;
            valetController = valet;
            cleaner = cleanerController;
            progressionRuntime = progression;
            panel = phonePanel;
            headerText = header;
            contentText = content;
            badgeText = badge;
            if (tabButtons != null) this.tabButtons = tabButtons;
            if (unlockButton != null) this.unlockButton = unlockButton;
            WireButtons();
            SubscribeEvents();
            RefreshView();
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PhoneMessageReceivedEvent>(HandleMessageReceived);
            EventBus.Subscribe<PhoneMessagesRestoredEvent>(HandleMessagesRestored);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PhoneMessageReceivedEvent>(HandleMessageReceived);
            EventBus.Unsubscribe<PhoneMessagesRestoredEvent>(HandleMessagesRestored);
        }

        private void HandleMessagesRestored(PhoneMessagesRestoredEvent evt)
        {
            RefreshView();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && State.IsOpen)
                {
                    playerController?.SuppressPauseForCurrentFrame();
                    if (_viewMode != PhoneViewMode.Home) GoHome();
                    else ClosePhone();
                    return;
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    TogglePhone();
                    return;
                }
                if (State.IsOpen)
                {
                    if (kb.digit1Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Messages);
                    else if (kb.digit2Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Map);
                    else if (kb.digit3Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Skills);
                    else if (kb.digit4Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Stats);
                    else if (kb.digit5Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Crew);
                    else if (kb.backspaceKey.wasPressedThisFrame) GoHome();

                    if (_viewMode == PhoneViewMode.Skills)
                    {
                        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) MoveSkillSelection(-1);
                        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) MoveSkillSelection(1);
                        else if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) UnlockSelectedSkill();
                    }
                }
            }

            if (State.IsOpen)
            {
                _statusRefreshTimer += Time.unscaledDeltaTime;
                if (_statusRefreshTimer >= 0.5f)
                {
                    _statusRefreshTimer = 0f;
                    RefreshStatusBar();
                }
            }
        }

        public bool TogglePhone()
        {
            if (State.IsOpen)
            {
                ClosePhone();
                return false;
            }
            if (valetController == null && Application.isPlaying) valetController = FindAnyObjectByType<ValetDriveController>();
            if (cleaner == null && Application.isPlaying) cleaner = FindAnyObjectByType<WindshieldCleaner>();
            if (parkingGuideController == null && Application.isPlaying) parkingGuideController = FindAnyObjectByType<ParkingGuideController>();
            bool isValet = valetController != null && valetController.IsDriving;
            bool isCleaning = cleaner != null && cleaner.IsCleaning;
            bool isGuiding = parkingGuideController != null && parkingGuideController.IsBusy;
            bool isPaused = playerController != null && playerController.IsMovementLocked;
            return TogglePhone(isValet || isPaused || isGuiding, isCleaning);
        }

        public bool TogglePhone(bool isValetDriving, bool isCleaning)
        {
            if (State.IsOpen)
            {
                ClosePhone();
                return false;
            }
            if (!State.TryOpen(isValetDriving, isCleaning)) return false;

            _viewMode = PhoneViewMode.Home;
            _settingsFeedback = string.Empty;

            if (playerController != null)
            {
                _savedMovementLocked = playerController.IsMovementLocked;
                _savedPauseSuppressed = playerController.IsPauseSuppressed;
                playerController.SetMovementLocked(true);
                playerController.SetPauseSuppressed(true);
            }
            if (panel != null) panel.SetActive(true);
            EventBus.Publish(new PhoneToggledEvent(true, State.ActiveTab));
            RefreshView();
            return true;
        }

        public void ClosePhone()
        {
            if (!State.IsOpen) return;
            State.Close();
            if (panel != null) panel.SetActive(false);
            if (playerController != null)
            {
                playerController.SetPauseSuppressed(_savedPauseSuppressed);
                playerController.SetMovementLocked(_savedMovementLocked);
            }
            EventBus.Publish(new PhoneToggledEvent(false, State.ActiveTab));
            RefreshView();
        }

        public void GoHome()
        {
            _viewMode = PhoneViewMode.Home;
            _settingsFeedback = string.Empty;
            RefreshView();
        }

        public void SelectTab(PhoneAppTab tab)
        {
            State.SelectTab(tab);
            _viewMode = tab switch
            {
                PhoneAppTab.Map => PhoneViewMode.Map,
                PhoneAppTab.Skills => PhoneViewMode.Skills,
                PhoneAppTab.Stats => PhoneViewMode.Stats,
                PhoneAppTab.Crew => PhoneViewMode.Crew,
                _ => PhoneViewMode.Messages
            };
            if (State.IsOpen)
            {
                EventBus.Publish(new PhoneToggledEvent(true, State.ActiveTab));
            }
            RefreshView();
        }

        public void MoveSkillSelection(int delta)
        {
            var ordered = GetOrderedSkillNodes();
            if (ordered.Count == 0) return;
            _selectedSkillIndex = ((_selectedSkillIndex + delta) % ordered.Count + ordered.Count) % ordered.Count;
            RefreshView();
        }

        public void SelectSkillById(string skillId)
        {
            var ordered = GetOrderedSkillNodes();
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].SkillId == skillId)
                {
                    _selectedSkillIndex = i;
                    RefreshView();
                    return;
                }
            }
        }

        public string GetSelectedSkillId()
        {
            var ordered = GetOrderedSkillNodes();
            if (ordered.Count == 0) return string.Empty;
            _selectedSkillIndex = Mathf.Clamp(_selectedSkillIndex, 0, ordered.Count - 1);
            return ordered[_selectedSkillIndex].SkillId;
        }

        public bool UnlockSelectedSkill()
        {
            string selectedId = GetSelectedSkillId();
            if (!string.IsNullOrEmpty(selectedId) && UnlockSkill(selectedId)) return true;
            return false;
        }

        public bool UnlockSkill(string skillId)
        {
            if (progressionRuntime == null) return false;
            bool unlocked = progressionRuntime.TryUnlockSkill(skillId);
            RefreshView();
            return unlocked;
        }

        public bool UnlockFirstAvailableSkill()
        {
            if (progressionRuntime == null || progressionRuntime.SkillTree == null) return false;
            SkillNodeSO best = null;
            foreach (var node in progressionRuntime.SkillTree.Nodes)
            {
                if (node == null || !progressionRuntime.SkillTree.CanUnlock(node.SkillId)) continue;
                if (best == null || CompareSkillOrder(node, best) < 0) best = node;
            }
            return best != null && UnlockSkill(best.SkillId);
        }

        private List<SkillNodeSO> GetOrderedSkillNodes()
        {
            var list = new List<SkillNodeSO>();
            if (progressionRuntime == null || progressionRuntime.SkillTree == null) return list;
            foreach (var node in progressionRuntime.SkillTree.Nodes)
            {
                if (node != null) list.Add(node);
            }
            list.Sort(CompareSkillOrder);
            return list;
        }

        private static int CompareSkillOrder(SkillNodeSO a, SkillNodeSO b)
        {
            int branchCompare = ((int)a.Branch).CompareTo((int)b.Branch);
            if (branchCompare != 0) return branchCompare;
            int levelCompare = a.RequiredLevel.CompareTo(b.RequiredLevel);
            if (levelCompare != 0) return levelCompare;
            return string.CompareOrdinal(a.SkillId, b.SkillId);
        }

        private void HandleMessageReceived(PhoneMessageReceivedEvent evt)
        {
            State.ReceiveMessage(evt.Sender, evt.MessageKey);
            if (State.IsOpen && _viewMode == PhoneViewMode.Messages) State.MarkMessagesRead();
            RefreshView();
        }

        private void RefreshView()
        {
            if (panel != null)
            {
                EnsurePhoneShellBuilt();
                panel.SetActive(State.IsOpen);
            }
            RefreshHeader();
            RefreshLegacyContentText();
            RefreshBadge();
            if (_phoneShellBuilt)
            {
                RefreshStatusBar();
                RebuildActiveScreen();
            }
        }

        private void EnsurePhoneShellBuilt()
        {
            if (_phoneShellBuilt || panel == null) return;
            if (panel.GetComponent<RectTransform>() == null) return;
            _phoneShellBuilt = true;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Hide legacy flat menu widgets so the sleek handheld phone takes over
            if (headerText != null) headerText.gameObject.SetActive(false);
            if (contentText != null) contentText.gameObject.SetActive(false);
            if (unlockButton != null) unlockButton.gameObject.SetActive(false);
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] != null) tabButtons[i].gameObject.SetActive(false);
                }
            }

            // Outer phone hardware chassis (rounded dark titanium bezel on bottom-right)
            var panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0f);
            panelRt.anchorMax = new Vector2(1f, 0f);
            panelRt.pivot = new Vector2(1f, 0f);
            panelRt.anchoredPosition = new Vector2(-28f, 24f);
            panelRt.sizeDelta = new Vector2(342f, 628f);

            var bodyImg = panel.GetComponent<Image>();
            if (bodyImg == null) bodyImg = panel.AddComponent<Image>();
            bodyImg.sprite = ProceduralUiSprites.GetRoundedRect(34);
            bodyImg.type = Image.Type.Sliced;
            bodyImg.color = new Color(0.11f, 0.13f, 0.18f, 0.99f);

            var dropShadow = panel.GetComponent<Shadow>();
            if (dropShadow == null) dropShadow = panel.AddComponent<Shadow>();
            dropShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            dropShadow.effectDistance = new Vector2(0f, -10f);

            // Side physical buttons (power right, volume left)
            CreateRoundedBox(panel.transform, "PowerBtn", 3, new Vector2(1f, 0.70f), new Vector2(1f, 0.70f), new Vector2(0f, 0.5f), new Vector2(-1f, 0f), new Vector2(4f, 46f), new Color(0.20f, 0.24f, 0.32f, 1f));
            CreateRoundedBox(panel.transform, "VolUpBtn", 3, new Vector2(0f, 0.75f), new Vector2(0f, 0.75f), new Vector2(1f, 0.5f), new Vector2(1f, 0f), new Vector2(4f, 34f), new Color(0.20f, 0.24f, 0.32f, 1f));
            CreateRoundedBox(panel.transform, "VolDnBtn", 3, new Vector2(0f, 0.67f), new Vector2(0f, 0.67f), new Vector2(1f, 0.5f), new Vector2(1f, 0f), new Vector2(4f, 34f), new Color(0.20f, 0.24f, 0.32f, 1f));

            // Inner metallic rim
            var rim = CreateRoundedBox(panel.transform, "InnerRim", 30, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.22f, 0.26f, 0.34f, 0.55f));
            Stretch(rim, 3f, 3f, 3f, 3f);

            // Rounded OLED glass display
            var screen = CreateRoundedBox(panel.transform, "PhoneScreen", 26, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.11f, 1f));
            Stretch(screen, 10f, 10f, 10f, 10f);
            screen.AddComponent<Mask>().showMaskGraphic = true;

            // Wallpaper / App backdrop layer inside masked rounded screen
            var wallGo = new GameObject("ScreenBackdrop", typeof(RectTransform));
            wallGo.layer = screen.layer;
            wallGo.transform.SetParent(screen.transform, false);
            Stretch(wallGo, 0f, 0f, 0f, 0f);
            _screenBackdropImage = wallGo.AddComponent<Image>();
            _screenBackdropImage.sprite = ProceduralUiSprites.GetPhoneWallpaper();
            _screenBackdropImage.color = Color.white;

            // Top Dynamic Island / Speaker Pill
            var island = CreateRoundedBox(screen.transform, "DynamicIsland", 10, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(92f, 18f), new Color(0.02f, 0.03f, 0.05f, 0.98f));
            var camDot = CreateCircle(island.transform, "FrontCam", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-12f, 0f), 8f, new Color(0.10f, 0.22f, 0.36f, 1f));
            CreateCircle(camDot.transform, "CamLens", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 4f, new Color(0.24f, 0.52f, 0.85f, 0.9f));

            // Status Bar (left of island: time, right of island: H+ + low battery)
            _statusTimeText = CreateLabel(screen.transform, "StatusTime", "08:00", new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(16f, -28f), new Vector2(0f, -6f), 12, font, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            _statusRightText = CreateLabel(screen.transform, "StatusRight", "H+  23%", new Vector2(0.64f, 1f), new Vector2(1f, 1f), new Vector2(0f, -28f), new Vector2(-16f, -6f), 11, font, new Color(1f, 0.72f, 0.28f), TextAnchor.MiddleRight, FontStyle.Bold);

            // App Header Bar (visible inside apps, hidden on Home)
            _appHeaderBar = CreateRoundedBox(screen.transform, "AppHeaderBar", 12, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(-18f, 40f), new Color(0.09f, 0.12f, 0.19f, 0.92f));
            CreatePillButton(_appHeaderBar.transform, "BackBtn", L("UI_Strings", "phone_back_home"), 10, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(70f, 28f), font, new Color(0.18f, 0.24f, 0.36f, 1f), 11, GoHome);
            _appTitleText = CreateLabel(_appHeaderBar.transform, "AppTitle", "APP", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(84f, 0f), new Vector2(-12f, 0f), 15, font, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);

            // Scrollable Viewport inside Screen
            var scrollGo = new GameObject("PhoneViewport", typeof(RectTransform));
            scrollGo.layer = screen.layer;
            scrollGo.transform.SetParent(screen.transform, false);
            var vpRt = scrollGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(8f, 46f);
            vpRt.offsetMax = new Vector2(-8f, -78f);
            scrollGo.AddComponent<RectMask2D>();
            _screenScroll = scrollGo.AddComponent<ScrollRect>();
            _screenScroll.horizontal = false;
            _screenScroll.vertical = true;
            _screenScroll.scrollSensitivity = 32f;
            _screenScroll.viewport = vpRt;

            var contentGo = new GameObject("ScreenContent", typeof(RectTransform));
            contentGo.layer = scrollGo.layer;
            contentGo.transform.SetParent(scrollGo.transform, false);
            _screenContent = contentGo.GetComponent<RectTransform>();
            _screenContent.anchorMin = new Vector2(0f, 1f);
            _screenContent.anchorMax = new Vector2(1f, 1f);
            _screenContent.pivot = new Vector2(0.5f, 1f);
            _screenContent.anchoredPosition = Vector2.zero;
            _screenContent.sizeDelta = new Vector2(0f, 470f);
            _screenScroll.content = _screenContent;

            // Sleek Bottom Dock / Gesture Bar inside Screen
            var dock = CreateRoundedBox(screen.transform, "BottomDock", 16, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-24f, 34f), new Color(0.04f, 0.06f, 0.10f, 0.85f));
            CreatePillButton(dock.transform, "NavBack", "◀", 10, new Vector2(0.18f, 0.5f), new Vector2(0.18f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 24f), font, new Color(0.14f, 0.18f, 0.26f, 0.9f), 12, () =>
            {
                if (_viewMode != PhoneViewMode.Home) GoHome();
                else ClosePhone();
            });
            CreatePillButton(dock.transform, "NavHome", "━━━", 8, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 24f), font, new Color(0.24f, 0.30f, 0.42f, 0.95f), 11, GoHome);
            CreatePillButton(dock.transform, "NavClose", "✕", 10, new Vector2(0.82f, 0.5f), new Vector2(0.82f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 24f), font, new Color(0.48f, 0.16f, 0.18f, 0.92f), 12, ClosePhone);

            // Cracked screen corner overlay (top-right, non-blocking raycastTarget=false)
            var crackGo = new GameObject("ScreenCrackOverlay", typeof(RectTransform));
            crackGo.layer = screen.layer;
            crackGo.transform.SetParent(screen.transform, false);
            var crackRt = crackGo.GetComponent<RectTransform>();
            crackRt.anchorMin = new Vector2(1f, 1f);
            crackRt.anchorMax = new Vector2(1f, 1f);
            crackRt.pivot = new Vector2(1f, 1f);
            crackRt.anchoredPosition = Vector2.zero;
            crackRt.sizeDelta = new Vector2(165f, 165f);
            var crackImg = crackGo.AddComponent<Image>();
            crackImg.sprite = ProceduralUiSprites.GetScreenCrackOverlay();
            crackImg.color = new Color(0.92f, 0.96f, 1f, 0.52f);
            crackImg.raycastTarget = false;

            // Black electrical tape holding the broken bottom-left bezel corner
            var tapeGo = new GameObject("BezelElectricalTape", typeof(RectTransform));
            tapeGo.layer = panel.layer;
            tapeGo.transform.SetParent(panel.transform, false);
            var tapeRt = tapeGo.GetComponent<RectTransform>();
            tapeRt.anchorMin = new Vector2(0f, 0f);
            tapeRt.anchorMax = new Vector2(0f, 0f);
            tapeRt.pivot = new Vector2(0.5f, 0.5f);
            tapeRt.anchoredPosition = new Vector2(18f, 18f);
            tapeRt.sizeDelta = new Vector2(76f, 22f);
            tapeRt.localRotation = Quaternion.Euler(0f, 0f, -38f);
            var tapeImg = tapeGo.AddComponent<Image>();
            tapeImg.sprite = ProceduralUiSprites.GetDuctTapeSprite();
            tapeImg.color = new Color(0.10f, 0.11f, 0.14f, 0.95f);
            tapeImg.raycastTarget = false;
        }

        private void RefreshStatusBar()
        {
            if (!_phoneShellBuilt || _statusTimeText == null) return;
            var timeSys = FindAnyObjectByType<TimeOfDaySystem>();
            string timeStr = "08:00";
            string dayStr = F("UI_Strings", "phone_day", 1);
            if (timeSys != null && timeSys.Clock != null)
            {
                int hour = Mathf.FloorToInt(timeSys.Clock.CurrentHour) % 24;
                int mins = Mathf.FloorToInt((timeSys.Clock.CurrentHour - Mathf.Floor(timeSys.Clock.CurrentHour)) * 60f);
                timeStr = $"{hour:00}:{mins:00}";
                dayStr = F("UI_Strings", "phone_day", timeSys.Clock.DayNumber);
            }
            _statusTimeText.text = timeStr;
            if (_homeClockText != null) _homeClockText.text = timeStr;

            var weather = WeatherSystem.Instance;
            string wLabel = WeatherLabel(weather != null ? weather.CurrentWeather : WeatherType.Clear);
            if (_homeDateText != null) _homeDateText.text = $"{dayStr} · {wLabel}";
            if (_statusRightText != null) _statusRightText.text = "H+  23%";
        }

        private void RebuildActiveScreen()
        {
            if (_screenContent == null) return;
            ClearChildren(_screenContent);
            _homeClockText = null;
            _homeDateText = null;

            bool isHome = _viewMode == PhoneViewMode.Home;
            if (_screenBackdropImage != null)
            {
                _screenBackdropImage.sprite = isHome ? ProceduralUiSprites.GetPhoneWallpaper() : null;
                _screenBackdropImage.color = isHome ? Color.white : new Color(0.05f, 0.07f, 0.11f, 1f);
            }
            if (_appHeaderBar != null) _appHeaderBar.SetActive(!isHome);
            if (_screenScroll != null)
            {
                var vpRt = _screenScroll.viewport;
                if (vpRt != null)
                {
                    vpRt.offsetMax = isHome ? new Vector2(-8f, -34f) : new Vector2(-8f, -78f);
                }
                _screenScroll.verticalNormalizedPosition = 1f;
            }

            switch (_viewMode)
            {
                case PhoneViewMode.Home:
                    BuildHomeScreen();
                    break;
                case PhoneViewMode.Messages:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_tab_messages");
                    BuildMessagesApp();
                    break;
                case PhoneViewMode.Map:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_app_map_title");
                    BuildMapApp();
                    break;
                case PhoneViewMode.Skills:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_tab_skills");
                    BuildSkillsApp();
                    break;
                case PhoneViewMode.Stats:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_app_profile_title");
                    BuildStatsApp();
                    break;
                case PhoneViewMode.Crew:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_app_crew_title");
                    BuildCrewApp();
                    break;
                case PhoneViewMode.Jobs:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_app_jobs_title");
                    BuildJobsApp();
                    break;
                case PhoneViewMode.Settings:
                    if (_appTitleText != null) _appTitleText.text = L("UI_Strings", "phone_app_settings_title");
                    BuildSettingsApp();
                    break;
            }
            RefreshStatusBar();
        }

        private void BuildHomeScreen()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _screenContent.sizeDelta = new Vector2(0f, 510f);

            // Big Clean Clock Widget
            _homeClockText = CreateLabel(_screenContent, "HomeClock", "08:00", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -68f), new Vector2(-12f, -12f), 42, font, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddTextShadow(_homeClockText);
            _homeDateText = CreateLabel(_screenContent, "HomeDate", $"{F("UI_Strings", "phone_day", 1)} · {WeatherLabel(WeatherType.Clear)}", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -92f), new Vector2(-12f, -66f), 12, font, new Color(0.82f, 0.88f, 0.96f, 0.92f), TextAnchor.MiddleCenter, FontStyle.Normal);

            // Glassmorphic Quick Wallet & Level Pill
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            int cash = bootstrap != null && bootstrap.Wallet != null ? bootstrap.Wallet.Balance : 0;
            int level = progressionRuntime != null && progressionRuntime.State != null ? progressionRuntime.State.Level : 1;
            int pts = progressionRuntime != null && progressionRuntime.State != null ? progressionRuntime.State.SkillPoints : 0;

            var glassPill = CreateRoundedBox(_screenContent, "GlassWalletPill", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(-24f, 44f), new Color(0.06f, 0.09f, 0.15f, 0.72f));
            CreateLabel(glassPill.transform, "CashVal", $"${cash}", new Vector2(0f, 0f), new Vector2(0.46f, 1f), new Vector2(16f, 0f), Vector2.zero, 18, font, new Color(0.32f, 0.94f, 0.56f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateLabel(glassPill.transform, "LvlVal", F("UI_Strings", "phone_level_points", level, pts), new Vector2(0.46f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-16f, 0f), 12, font, new Color(1f, 0.86f, 0.36f), TextAnchor.MiddleRight, FontStyle.Bold);

            // 3x2 Sleek Squircle App Icons (label cleanly below each squircle, just like iOS/Android)
            float col1 = -92f;
            float col2 = 0f;
            float col3 = 92f;
            float row1 = -172f;
            float row2 = -296f;

            string msgBadge = State.UnreadCount > 0 ? State.UnreadCount.ToString() : string.Empty;
            string skillBadge = pts > 0 ? $"+{pts}" : string.Empty;

            CreateSquircleApp(_screenContent, "AppMessages", "MSG", L("UI_Strings", "phone_tab_messages"), msgBadge, new Vector2(col1, row1), font, new Color(0.14f, 0.68f, 0.38f, 1f), () => SelectTab(PhoneAppTab.Messages));
            CreateSquircleApp(_screenContent, "AppMap", "MAP", L("UI_Strings", "phone_icon_map"), string.Empty, new Vector2(col2, row1), font, new Color(0.18f, 0.50f, 0.88f, 1f), () => SelectTab(PhoneAppTab.Map));
            CreateSquircleApp(_screenContent, "AppSkills", "SKL", L("UI_Strings", "phone_tab_skills"), skillBadge, new Vector2(col3, row1), font, new Color(0.92f, 0.58f, 0.12f, 1f), () => SelectTab(PhoneAppTab.Skills));

            CreateSquircleApp(_screenContent, "AppStats", "PER", L("UI_Strings", "phone_icon_profile"), string.Empty, new Vector2(col1, row2), font, new Color(0.56f, 0.30f, 0.86f, 1f), () => SelectTab(PhoneAppTab.Stats));
            CreateSquircleApp(_screenContent, "AppCrew", "EQP", L("UI_Strings", "phone_tab_crew"), string.Empty, new Vector2(col2, row2), font, new Color(0.86f, 0.28f, 0.28f, 1f), () => SelectTab(PhoneAppTab.Crew));
            CreateSquircleApp(_screenContent, "AppSettings", "CFG", L("UI_Strings", "phone_app_settings_title"), string.Empty, new Vector2(col3, row2), font, new Color(0.32f, 0.38f, 0.48f, 1f), () =>
            {
                _viewMode = PhoneViewMode.Settings;
                RefreshView();
            });

            // Quick Access Bar: Laburitos del Celu
            var bootstrapForJobs = bootstrap;
            var jobsRuntime = bootstrapForJobs != null ? bootstrapForJobs.StreetJobsRuntime : FindAnyObjectByType<StreetJobsRuntime>();
            int activeJobsCount = jobsRuntime != null && jobsRuntime.Board != null ? jobsRuntime.Board.ActiveJobs.Count : 0;
            var jobsCard = CreateRoundedBox(_screenContent, "AppJobsCard", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -412f), new Vector2(-24f, 44f), new Color(0.18f, 0.14f, 0.06f, 0.94f));
            var jobsBtn = jobsCard.AddComponent<Button>();
            jobsBtn.targetGraphic = jobsCard.GetComponent<Image>();
            jobsBtn.onClick.AddListener(() =>
            {
                _viewMode = PhoneViewMode.Jobs;
                RefreshView();
            });
            CreateLabel(jobsCard.transform, "JobsTitle", F("UI_Strings", "phone_jobs_card", activeJobsCount), new Vector2(0f, 0f), new Vector2(0.84f, 1f), new Vector2(14f, 0f), Vector2.zero, 12, font, new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateLabel(jobsCard.transform, "JobsArrow", ">", new Vector2(0.84f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-12f, 0f), 14, font, new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleRight, FontStyle.Bold);

            // Subtle Street Tip / Hint card at bottom of Home
            var tipCard = CreateRoundedBox(_screenContent, "HomeHintCard", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -464f), new Vector2(-24f, 44f), new Color(0.05f, 0.08f, 0.14f, 0.64f));
            CreateLabel(tipCard.transform, "HintTxt", L("UI_Strings", "phone_home_hint"), Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f), 11, font, new Color(0.70f, 0.78f, 0.88f), TextAnchor.MiddleCenter, FontStyle.Normal);
        }

        private void BuildJobsApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            var jobsRuntime = bootstrap != null ? bootstrap.StreetJobsRuntime : FindAnyObjectByType<StreetJobsRuntime>();
            float y = -8f;

            if (jobsRuntime == null || jobsRuntime.Board == null)
            {
                _screenContent.sizeDelta = new Vector2(0f, 420f);
                var emptyCard = CreateRoundedBox(_screenContent, "JobsUnavailable", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(-24f, 84f), new Color(0.10f, 0.14f, 0.21f, 0.90f));
                CreateLabel(emptyCard.transform, "EmptyMsg", L("UI_Strings", "phone_jobs_no_signal"), Vector2.zero, Vector2.one, new Vector2(14f, 8f), new Vector2(-14f, -8f), 13, font, new Color(0.68f, 0.76f, 0.86f), TextAnchor.MiddleCenter, FontStyle.Normal);
                return;
            }

            var trust = jobsRuntime.TrustState;
            if (trust != null)
            {
                string[] contacts = { ContactTrustState.ContactElNegro, ContactTrustState.ContactLaBeba, ContactTrustState.ContactCaboSosa };
                var trustCard = CreateRoundedBox(_screenContent, "TrustSummary", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 74f), new Color(0.08f, 0.12f, 0.18f, 0.94f));
                var sb = new StringBuilder();
                for (int i = 0; i < contacts.Length; i++)
                {
                    if (i > 0) sb.Append('\n');
                    int val = trust.GetTrust(contacts[i]);
                    sb.Append(trust.GetDisplayName(contacts[i])).Append(": ").Append(val).Append("/100 (").Append(TrustTierLabel(trust.GetTier(contacts[i]))).Append(')');
                }
                CreateLabel(trustCard.transform, "TrustTitle", L("UI_Strings", "phone_jobs_trust_title"), new Vector2(0f, 0.70f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -2f), 10, font, new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleLeft, FontStyle.Bold);
                CreateLabel(trustCard.transform, "TrustRows", sb.ToString(), new Vector2(0f, 0f), new Vector2(1f, 0.72f), new Vector2(12f, 4f), new Vector2(-12f, 0f), 11, font, new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleLeft, FontStyle.Normal);
                y -= 84f;
            }

            var jobs = jobsRuntime.Board.ActiveJobs;
            if (jobs.Count == 0)
            {
                var emptyCard = CreateRoundedBox(_screenContent, "JobsEmpty", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 72f), new Color(0.10f, 0.14f, 0.21f, 0.90f));
                CreateLabel(emptyCard.transform, "EmptyMsg", L("UI_Strings", "phone_jobs_empty"), Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -6f), 12, font, new Color(0.68f, 0.76f, 0.86f), TextAnchor.MiddleCenter, FontStyle.Normal);
                y -= 80f;
            }
            else
            {
                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i];
                    var def = job.Definition;
                    string contactName = trust != null ? trust.GetDisplayName(def.ContactId) : ContactDisplayName(def.ContactId);
                    bool isCompleted = job.Status == StreetJobStatus.Completed;
                    bool isExpired = job.Status == StreetJobStatus.Expired;
                    string statusTag = isCompleted
                        ? L("UI_Strings", "phone_job_status_done")
                        : isExpired
                            ? L("UI_Strings", "phone_job_status_expired")
                            : F("UI_Strings", "phone_job_status_blocks", job.BlocksRemaining);
                    Color bgColor = isCompleted
                        ? new Color(0.08f, 0.22f, 0.14f, 0.95f)
                        : isExpired
                            ? new Color(0.20f, 0.10f, 0.10f, 0.90f)
                            : new Color(0.11f, 0.16f, 0.24f, 0.96f);

                    string objectiveLabel = ObjectiveLabel(def.ObjectiveType);
                    string jobDesc = !string.IsNullOrEmpty(def.MessageKey) ? L("UI_Strings", def.MessageKey) : string.Empty;
                    if (string.IsNullOrEmpty(jobDesc) || jobDesc.StartsWith("[")) jobDesc = objectiveLabel;
                    var card = CreateRoundedBox(_screenContent, $"Job_{i}", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 84f), bgColor);
                    CreateLabel(card.transform, "JobHeader", $"{contactName}{statusTag}", new Vector2(0f, 0.66f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -4f), 11, font, new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleLeft, FontStyle.Bold);
                    CreateLabel(card.transform, "JobDesc", $"{objectiveLabel}: {jobDesc}", new Vector2(0f, 0.30f), new Vector2(1f, 0.68f), new Vector2(12f, 0f), new Vector2(-12f, 0f), 10, font, new Color(0.86f, 0.90f, 0.96f), TextAnchor.UpperLeft, FontStyle.Normal);
                    CreateLabel(card.transform, "JobProg", F("UI_Strings", "phone_job_progress", job.Progress, def.TargetCount, def.RewardCash, def.RewardTrust), new Vector2(0f, 0f), new Vector2(1f, 0.32f), new Vector2(12f, 4f), new Vector2(-12f, 0f), 10, font, new Color(0.45f, 0.94f, 0.62f), TextAnchor.MiddleLeft, FontStyle.Bold);
                    y -= 92f;
                }
            }

            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildMessagesApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (State.Messages.Count == 0)
            {
                _screenContent.sizeDelta = new Vector2(0f, 420f);
                var emptyCard = CreateRoundedBox(_screenContent, "EmptyCard", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(-24f, 84f), new Color(0.10f, 0.14f, 0.21f, 0.90f));
                CreateLabel(emptyCard.transform, "EmptyMsg", L("UI_Strings", "phone_messages_empty"), Vector2.zero, Vector2.one, new Vector2(14f, 8f), new Vector2(-14f, -8f), 13, font, new Color(0.68f, 0.76f, 0.86f), TextAnchor.MiddleCenter, FontStyle.Normal);
                return;
            }

            float y = -8f;
            for (int i = State.Messages.Count - 1; i >= 0; i--)
            {
                var msg = State.Messages[i];
                var bubble = CreateRoundedBox(_screenContent, $"Msg_{i}", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 70f), new Color(0.11f, 0.16f, 0.24f, 0.96f));
                CreateLabel(bubble.transform, "Sender", msg.Sender, new Vector2(0f, 0.60f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -4f), 12, font, new Color(0.35f, 0.92f, 0.62f), TextAnchor.MiddleLeft, FontStyle.Bold);
                CreateLabel(bubble.transform, "Body", L("UI_Strings", msg.MessageKey), new Vector2(0f, 0f), new Vector2(1f, 0.62f), new Vector2(14f, 6f), new Vector2(-14f, 0f), 12, font, new Color(0.92f, 0.95f, 0.99f), TextAnchor.UpperLeft, FontStyle.Normal);
                y -= 78f;
            }
            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildMapApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var zones = FindObjectsByType<StreetZone>();
            var survival = playerController != null ? playerController.GetComponent<SurvivalRuntime>() : FindAnyObjectByType<SurvivalRuntime>();
            int day = survival != null ? survival.CurrentDay : 1;

            string[] order = { "urbano", "estadio", "peligroso", "ricos" };
            float y = -8f;

            for (int b = 0; b < order.Length; b++)
            {
                string barrio = order[b];
                bool expanded = _expandedBarrio == barrio;
                int totalInBarrio = 0;
                int ownedInBarrio = 0;
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] == null) continue;
                    string zb = zones[i].Config != null && !string.IsNullOrEmpty(zones[i].Config.NeighborhoodId) ? zones[i].Config.NeighborhoodId : "urbano";
                    if (zb != barrio) continue;
                    totalInBarrio++;
                    if (zones[i].OwnerId == "Player") ownedInBarrio++;
                }

                bool matchDay = barrio == "estadio" && StadiumEventCalendar.IsStadiumMatchDay(day);
                string title = $"{(expanded ? "▼" : "▶")}  {L("UI_Strings", "neighborhood_" + barrio)}   ({ownedInBarrio}/{totalInBarrio})";
                if (matchDay) title += "  ★";

                string capturedBarrio = barrio;
                Color headerCol = expanded ? new Color(0.16f, 0.38f, 0.66f, 0.98f) : new Color(0.11f, 0.15f, 0.23f, 0.96f);
                CreatePillButton(_screenContent, $"Barrio_{barrio}", title, 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 42f), font, headerCol, 12, () =>
                {
                    _expandedBarrio = _expandedBarrio == capturedBarrio ? string.Empty : capturedBarrio;
                    RefreshView();
                });
                y -= 48f;

                if (expanded)
                {
                    for (int i = 0; i < zones.Length; i++)
                    {
                        var z = zones[i];
                        if (z == null) continue;
                        string zb = z.Config != null && !string.IsNullOrEmpty(z.Config.NeighborhoodId) ? z.Config.NeighborhoodId : "urbano";
                        if (zb != barrio) continue;

                        bool mine = z.OwnerId == "Player";
                        var zCard = CreateRoundedBox(_screenContent, $"Zone_{z.ZoneId}", 12, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-26f, 36f), mine ? new Color(0.10f, 0.28f, 0.18f, 0.95f) : new Color(0.13f, 0.14f, 0.21f, 0.95f));
                        CreateLabel(zCard.transform, "ZName", ZoneDisplayName(z), new Vector2(0f, 0f), new Vector2(0.56f, 1f), new Vector2(12f, 0f), new Vector2(-2f, 0f), 11, font, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                        CreateLabel(zCard.transform, "ZState", ZoneStateLabel(z), new Vector2(0.56f, 0f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-10f, 0f), 11, font, mine ? new Color(0.45f, 0.98f, 0.62f) : new Color(1f, 0.78f, 0.36f), TextAnchor.MiddleRight, FontStyle.Bold);
                        y -= 40f;
                    }
                    y -= 6f;
                }
            }
            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildSkillsApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (progressionRuntime == null || progressionRuntime.SkillTree == null)
            {
                _screenContent.sizeDelta = new Vector2(0f, 420f);
                CreateLabel(_screenContent, "NoSkills", L("UI_Strings", "phone_no_skills"), new Vector2(0f, 0.5f), new Vector2(1f, 0.8f), new Vector2(12f, 0f), new Vector2(-12f, 0f), 13, font, Color.gray, TextAnchor.MiddleCenter, FontStyle.Normal);
                return;
            }

            int pts = progressionRuntime.State != null ? progressionRuntime.State.SkillPoints : 0;
            int lvl = progressionRuntime.State != null ? progressionRuntime.State.Level : 1;

            var topInfo = CreateRoundedBox(_screenContent, "SkillPtsBar", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-14f, 34f), new Color(0.11f, 0.15f, 0.23f, 0.96f));
            CreateLabel(topInfo.transform, "Pts", F("UI_Strings", "phone_skills_points", lvl, pts), Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f), 12, font, new Color(1f, 0.84f, 0.30f), TextAnchor.MiddleCenter, FontStyle.Bold);

            // 3 Rounded Branch Filter Pills
            CreatePillButton(_screenContent, "BranchLaburo", L("UI_Strings", "skills_branch_laburo"), 12, new Vector2(0.17f, 1f), new Vector2(0.17f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(90f, 30f), font, _skillBranchFilter == SkillBranch.LaburoYChamuyo ? new Color(0.88f, 0.56f, 0.12f, 1f) : new Color(0.13f, 0.17f, 0.25f, 1f), 11, () => { _skillBranchFilter = SkillBranch.LaburoYChamuyo; RefreshView(); });
            CreatePillButton(_screenContent, "BranchCalle", L("UI_Strings", "skills_branch_calle"), 12, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(90f, 30f), font, _skillBranchFilter == SkillBranch.CalleYPinas ? new Color(0.88f, 0.56f, 0.12f, 1f) : new Color(0.13f, 0.17f, 0.25f, 1f), 11, () => { _skillBranchFilter = SkillBranch.CalleYPinas; RefreshView(); });
            CreatePillButton(_screenContent, "BranchSuperv", L("UI_Strings", "skills_branch_superv"), 12, new Vector2(0.83f, 1f), new Vector2(0.83f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(90f, 30f), font, _skillBranchFilter == SkillBranch.SupervivenciaYVicio ? new Color(0.88f, 0.56f, 0.12f, 1f) : new Color(0.13f, 0.17f, 0.25f, 1f), 11, () => { _skillBranchFilter = SkillBranch.SupervivenciaYVicio; RefreshView(); });

            var ordered = GetOrderedSkillNodes();
            float y = -84f;
            for (int i = 0; i < ordered.Count; i++)
            {
                var node = ordered[i];
                if (node.Branch != _skillBranchFilter) continue;

                bool unlocked = progressionRuntime.SkillTree.IsUnlocked(node.SkillId);
                bool canUnlock = progressionRuntime.SkillTree.CanUnlock(node.SkillId);
                Color cardCol = unlocked ? new Color(0.10f, 0.28f, 0.18f, 0.96f)
                    : (canUnlock ? new Color(0.24f, 0.19f, 0.09f, 0.96f) : new Color(0.10f, 0.13f, 0.19f, 0.92f));

                string description = string.IsNullOrEmpty(node.DescriptionKey) ? string.Empty : L("Skills_Strings", node.DescriptionKey);
                bool hasDescription = !string.IsNullOrEmpty(description) && !description.StartsWith("[");
                float cardHeight = hasDescription ? 86f : 58f;

                var card = CreateRoundedBox(_screenContent, $"Skill_{node.SkillId}", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, cardHeight), cardCol);
                string name = L("Skills_Strings", node.DisplayNameKey);
                if (hasDescription)
                {
                    CreateLabel(card.transform, "Name", name, new Vector2(0f, 0.68f), new Vector2(0.68f, 1f), new Vector2(12f, 0f), new Vector2(-4f, -4f), 12, font, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                    CreateLabel(card.transform, "Desc", description, new Vector2(0f, 0.30f), new Vector2(0.68f, 0.68f), new Vector2(12f, 0f), new Vector2(-4f, 0f), 10, font, new Color(0.82f, 0.88f, 0.95f), TextAnchor.UpperLeft, FontStyle.Normal);
                    CreateLabel(card.transform, "Req", F("UI_Strings", "phone_skill_req", node.RequiredLevel, node.CostPoints), new Vector2(0f, 0f), new Vector2(0.68f, 0.30f), new Vector2(12f, 2f), new Vector2(-4f, 0f), 10, font, new Color(0.72f, 0.80f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal);
                }
                else
                {
                    CreateLabel(card.transform, "Name", name, new Vector2(0f, 0.50f), new Vector2(0.68f, 1f), new Vector2(12f, 0f), new Vector2(-4f, -4f), 12, font, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                    CreateLabel(card.transform, "Req", F("UI_Strings", "phone_skill_req", node.RequiredLevel, node.CostPoints), new Vector2(0f, 0f), new Vector2(0.68f, 0.50f), new Vector2(12f, 4f), new Vector2(-4f, 0f), 11, font, new Color(0.72f, 0.80f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Normal);
                }

                if (unlocked)
                {
                    CreateLabel(card.transform, "Done", L("UI_Strings", "phone_skill_active"), new Vector2(0.68f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-12f, 0f), 11, font, new Color(0.45f, 0.98f, 0.62f), TextAnchor.MiddleRight, FontStyle.Bold);
                }
                else if (canUnlock)
                {
                    string capturedId = node.SkillId;
                    CreatePillButton(card.transform, "UnlockBtn", L("UI_Strings", "phone_skill_unlock_short"), 12, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(78f, 32f), font, new Color(0.16f, 0.60f, 0.34f, 1f), 11, () => UnlockSkill(capturedId));
                }
                else
                {
                    CreateLabel(card.transform, "Locked", L("UI_Strings", "phone_skill_locked"), new Vector2(0.68f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-12f, 0f), 10, font, new Color(0.52f, 0.58f, 0.68f), TextAnchor.MiddleRight, FontStyle.Normal);
                }
                y -= cardHeight + 8f;
            }
            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildStatsApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            int cash = bootstrap != null && bootstrap.Wallet != null ? bootstrap.Wallet.Balance : 0;
            int stash = bootstrap != null && bootstrap.TentStash != null ? bootstrap.TentStash.StoredCash : 0;
            int level = progressionRuntime != null && progressionRuntime.State != null ? progressionRuntime.State.Level : 1;
            int xp = progressionRuntime != null && progressionRuntime.State != null ? progressionRuntime.State.Xp : 0;
            int xpNext = progressionRuntime != null && progressionRuntime.State != null ? Mathf.Max(1, progressionRuntime.State.XpToNextLevel) : 100;
            int pts = progressionRuntime != null && progressionRuntime.State != null ? progressionRuntime.State.SkillPoints : 0;

            var witness = FindAnyObjectByType<CrimeWitnessSystem>();
            int stars = witness != null && witness.Router != null ? witness.Router.RecognitionState.WantedStars : 0;

            var zones = FindObjectsByType<StreetZone>();
            int ownedZones = 0;
            for (int i = 0; i < zones.Length; i++) if (zones[i] != null && zones[i].OwnerId == "Player") ownedZones++;

            var cuidas = FindObjectsByType<CuidacochesAI>();
            int friends = 0;
            for (int i = 0; i < cuidas.Length; i++) if (cuidas[i] != null && cuidas[i].Logic != null && cuidas[i].Logic.RelationTier == CuidacochesRelationTier.Friend) friends++;

            float y = -8f;

            var lvlCard = CreateRoundedBox(_screenContent, "CardLevel", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 84f), new Color(0.11f, 0.16f, 0.26f, 0.96f));
            CreateLabel(lvlCard.transform, "Lvl", F("UI_Strings", "phone_stats_level", level, pts), new Vector2(0f, 0.58f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -4f), 15, font, new Color(1f, 0.86f, 0.30f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateLabel(lvlCard.transform, "Xp", F("UI_Strings", "phone_stats_xp", xp, xpNext), new Vector2(0f, 0.30f), new Vector2(1f, 0.58f), new Vector2(14f, 0f), new Vector2(-14f, 0f), 11, font, new Color(0.78f, 0.86f, 0.96f), TextAnchor.MiddleLeft, FontStyle.Normal);
            var xpBg = CreateRoundedBox(lvlCard.transform, "XpBg", 5, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-28f, 10f), new Color(0.05f, 0.07f, 0.11f, 1f));
            var xpFill = CreateRoundedBox(xpBg.transform, "XpFill", 5, new Vector2(0f, 0f), new Vector2(Mathf.Clamp01((float)xp / xpNext), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.22f, 0.86f, 0.48f, 1f));
            Stretch(xpFill, 0f, 0f, 0f, 0f);
            y -= 92f;

            BuildStatRow(L("UI_Strings", "phone_stat_cash"), $"${cash}", new Color(0.32f, 0.95f, 0.56f), font, ref y);
            BuildStatRow(L("UI_Strings", "phone_stat_stash"), $"${stash}", new Color(1f, 0.82f, 0.34f), font, ref y);
            BuildStatRow(L("UI_Strings", "phone_stat_zones"), $"{ownedZones} / {zones.Length}", new Color(0.38f, 0.78f, 1f), font, ref y);
            BuildStatRow(L("UI_Strings", "phone_stat_friends"), friends.ToString(), new Color(0.55f, 0.95f, 0.72f), font, ref y);
            BuildStatRow(L("UI_Strings", "phone_stat_stars"), stars > 0 ? new string('★', stars) : L("UI_Strings", "phone_stat_clean"), stars > 0 ? new Color(1f, 0.36f, 0.34f) : new Color(0.68f, 0.90f, 0.76f), font, ref y);

            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildStatRow(string label, string value, Color valColor, Font font, ref float y)
        {
            var card = CreateRoundedBox(_screenContent, $"Stat_{label}", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 44f), new Color(0.10f, 0.14f, 0.21f, 0.95f));
            CreateLabel(card.transform, "L", label, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(14f, 0f), Vector2.zero, 12, font, new Color(0.84f, 0.89f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal);
            CreateLabel(card.transform, "V", value, new Vector2(0.62f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-14f, 0f), 14, font, valColor, TextAnchor.MiddleRight, FontStyle.Bold);
            y -= 50f;
        }

        private void BuildCrewApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindAnyObjectByType<EmpireRuntime>();
            var workers = runtime != null && runtime.Roster != null ? runtime.Roster.Workers : null;

            if (workers == null || workers.Count == 0)
            {
                _screenContent.sizeDelta = new Vector2(0f, 420f);
                var emptyCard = CreateRoundedBox(_screenContent, "EmptyCrew", 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(-24f, 84f), new Color(0.10f, 0.14f, 0.21f, 0.90f));
                CreateLabel(emptyCard.transform, "CrewEmpty", L("UI_Strings", "crew_empty"), Vector2.zero, Vector2.one, new Vector2(14f, 8f), new Vector2(-14f, -8f), 13, font, new Color(0.72f, 0.78f, 0.88f), TextAnchor.MiddleCenter, FontStyle.Normal);
                return;
            }

            var allZones = FindObjectsByType<StreetZone>();
            var playerZones = new List<StreetZone>();
            for (int z = 0; z < allZones.Length; z++)
            {
                if (allZones[z] != null && allZones[z].OwnerId == "Player") playerZones.Add(allZones[z]);
            }

            float y = -8f;
            for (int i = 0; i < workers.Count; i++)
            {
                var w = workers[i];
                if (w == null) continue;
                bool expanded = _expandedWorkerId == w.WorkerId;
                bool slacking = w.WorkState == WorkerWorkState.Slacking;
                string capturedId = w.WorkerId;

                Color cardCol = slacking ? new Color(0.42f, 0.16f, 0.15f, 0.96f) : new Color(0.11f, 0.16f, 0.24f, 0.96f);
                string zoneName = ZoneDisplayNameById(w.AssignedZoneId, allZones);
                CreatePillButton(_screenContent, $"Worker_{w.WorkerId}", $"{(expanded ? "▼" : "▶")}  {w.WorkerId} · {zoneName} · ${w.DeclaredCash}", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 44f), font, cardCol, 12, () =>
                {
                    _expandedWorkerId = _expandedWorkerId == capturedId ? string.Empty : capturedId;
                    RefreshView();
                });
                y -= 48f;

                if (expanded)
                {
                    var actionsBox = CreateRoundedBox(_screenContent, $"WorkerActions_{w.WorkerId}", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-22f, 84f), new Color(0.08f, 0.11f, 0.17f, 0.98f));
                    CreateLabel(actionsBox.transform, "WStatus", F("UI_Strings", "phone_worker_status", WorkerStateLabel(w.WorkState), w.Loyalty), new Vector2(0f, 0.60f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, 0f), 11, font, slacking ? new Color(1f, 0.55f, 0.45f) : new Color(0.65f, 0.95f, 0.78f), TextAnchor.MiddleLeft, FontStyle.Bold);

                    string nextZone = string.Empty;
                    for (int z = 0; z < playerZones.Count; z++)
                    {
                        if (playerZones[z].ZoneId != w.AssignedZoneId) { nextZone = playerZones[z].ZoneId; break; }
                    }
                    bool hasNextZone = !string.IsNullOrEmpty(nextZone);
                    string nextZoneName = hasNextZone ? ZoneDisplayNameById(nextZone, allZones) : string.Empty;
                    var reassignButton = CreatePillButton(actionsBox.transform, "ReassignBtn", hasNextZone ? F("UI_Strings", "phone_worker_move_to", nextZoneName) : L("UI_Strings", "phone_worker_no_other_zone"), 12, new Vector2(0.30f, 0.28f), new Vector2(0.30f, 0.28f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(142f, 32f), font, hasNextZone ? new Color(0.18f, 0.42f, 0.70f, 1f) : new Color(0.16f, 0.18f, 0.24f, 0.75f), 11, () =>
                    {
                        if (!string.IsNullOrEmpty(nextZone)) TryReassignWorkerFromPhone(capturedId, nextZone);
                    });
                    if (reassignButton != null) reassignButton.interactable = hasNextZone;
                    CreatePillButton(actionsBox.transform, "FireBtn", L("UI_Strings", "crew_fire"), 12, new Vector2(0.79f, 0.28f), new Vector2(0.79f, 0.28f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 32f), font, new Color(0.64f, 0.18f, 0.18f, 1f), 11, () =>
                    {
                        TryFireWorkerFromPhone(capturedId);
                    });
                    y -= 90f;
                }
            }
            _screenContent.sizeDelta = new Vector2(0f, Mathf.Max(440f, -y + 16f));
        }

        private void BuildSettingsApp()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _screenContent.sizeDelta = new Vector2(0f, 420f);
            bool isEn = CoreServices.LocaleService != null && CoreServices.LocaleService.CurrentLocaleCode == "en";

            CreatePillButton(_screenContent, "SetLangBtn", L("UI_Strings", "phone_language_button"), 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-20f, 48f), font, new Color(0.16f, 0.34f, 0.56f, 1f), 13, () =>
            {
                var hud = FindAnyObjectByType<MinimalHudController>();
                if (hud != null) hud.ToggleLanguage();
                else if (CoreServices.LocaleService != null) CoreServices.LocaleService.SetLocale(isEn ? "es" : "en");
                _settingsFeedback = L("UI_Strings", isEn ? "phone_language_feedback_es" : "phone_language_feedback_en");
                RefreshView();
            });

            CreatePillButton(_screenContent, "SetSaveBtn", L("UI_Strings", "phone_save_button"), 16, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(-20f, 48f), font, new Color(0.14f, 0.52f, 0.32f, 1f), 13, () =>
            {
                var bootstrap = FindAnyObjectByType<GameBootstrap>();
                bool ok = bootstrap != null && bootstrap.SaveCurrentState();
                _settingsFeedback = L("UI_Strings", ok ? "phone_save_ok" : "phone_save_fail");
                RefreshView();
            });

            if (!string.IsNullOrEmpty(_settingsFeedback))
            {
                var fbCard = CreateRoundedBox(_screenContent, "SetFbCard", 14, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(-24f, 40f), new Color(0.10f, 0.28f, 0.18f, 0.92f));
                CreateLabel(fbCard.transform, "SetFeedback", _settingsFeedback, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f), 12, font, new Color(0.50f, 1f, 0.65f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }

        private void CreateSquircleApp(Transform parent, string name, string iconCode, string title, string badge, Vector2 anchoredPos, Font font, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            holder.layer = parent.gameObject.layer;
            holder.transform.SetParent(parent, false);
            var hrt = holder.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.5f, 1f);
            hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = anchoredPos;
            hrt.sizeDelta = new Vector2(84f, 106f);

            var squircle = CreateRoundedBox(holder.transform, "Squircle", 20, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(68f, 68f), color);
            var shadow = squircle.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -4f);

            // Subtle glass highlight sheen on top half of icon
            CreateRoundedBox(squircle.transform, "Sheen", 16, new Vector2(0f, 0.52f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-6f, -4f), new Color(1f, 1f, 1f, 0.14f));

            var btn = squircle.AddComponent<Button>();
            btn.targetGraphic = squircle.GetComponent<Image>();
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.20f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var iconTxt = CreateLabel(squircle.transform, "IconCode", iconCode, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17, font, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddTextShadow(iconTxt);

            var labelTxt = CreateLabel(holder.transform, "AppLabel", title, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(0f, 28f), 12, font, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddTextShadow(labelTxt);

            if (!string.IsNullOrEmpty(badge))
            {
                var b = CreateCircle(squircle.transform, "Badge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), 24f, new Color(0.92f, 0.20f, 0.18f, 1f));
                CreateLabel(b.transform, "BadgeTxt", badge, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 11, font, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }

        private static GameObject CreateRoundedBox(Transform parent, string name, int radius, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(radius);
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private static GameObject CreateCircle(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, float diameter, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(diameter, diameter);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetCircle();
            img.color = color;
            return go;
        }

        private static void Stretch(GameObject go, float left, float bottom, float right, float top)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void AddTextShadow(Text txt)
        {
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(0f, -1.5f);
        }

        private static Text CreateLabel(Transform parent, string name, string content, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, int fontSize, Font font, Color color, TextAnchor alignment, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.lineSpacing = 1.15f;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            txt.text = content;
            return txt;
        }

        private static Button CreatePillButton(Transform parent, string name, string label, int radius, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Font font, Color color, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreateRoundedBox(parent, name, radius, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, color);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.18f);
            colors.disabledColor = new Color(0.35f, 0.35f, 0.38f, 0.7f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            CreateLabel(go.transform, "Label", label, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f), fontSize, font, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void RefreshHeader()
        {
            if (headerText == null) return;
            headerText.text = L("UI_Strings", "phone_title") + " · " + TabLabel(State.ActiveTab);
        }

        private void RefreshBadge()
        {
            if (badgeText == null) return;
            int unread = State.UnreadCount;
            if (unread <= 0)
            {
                badgeText.text = string.Empty;
                return;
            }
            string pattern = L("UI_Strings", "phone_unread_badge");
            badgeText.text = pattern.StartsWith("[") ? unread.ToString() : string.Format(pattern, unread);
        }

        private void RefreshLegacyContentText()
        {
            if (contentText == null) return;
            switch (State.ActiveTab)
            {
                case PhoneAppTab.Map:
                    RefreshMapContent();
                    break;
                case PhoneAppTab.Skills:
                    RefreshSkillsContent();
                    break;
                case PhoneAppTab.Stats:
                    RefreshStatsContent();
                    break;
                case PhoneAppTab.Crew:
                    RefreshCrewContent();
                    break;
                default:
                    RefreshMessagesContent();
                    break;
            }
        }

        private void RefreshCrewContent()
        {
            var runtime = EmpireRuntime.Instance != null
                ? EmpireRuntime.Instance
                : FindAnyObjectByType<EmpireRuntime>();
            contentText.text = BuildCrewText(runtime != null ? runtime.Roster : null);
        }

        public string BuildCrewText(WorkerRosterState roster)
        {
            var sb = new StringBuilder();
            sb.Append(L("UI_Strings", "crew_header"));
            if (roster == null || roster.Workers.Count == 0)
            {
                sb.Append('\n').Append(L("UI_Strings", "crew_empty"));
                return sb.ToString();
            }
            var zones = FindObjectsByType<StreetZone>();
            for (int i = 0; i < roster.Workers.Count; i++)
            {
                var worker = roster.Workers[i];
                if (worker == null) continue;
                string zoneName = worker.AssignedZoneId;
                for (int z = 0; z < zones.Length; z++)
                {
                    if (zones[z] != null && zones[z].ZoneId == worker.AssignedZoneId)
                    {
                        zoneName = ZoneDisplayName(zones[z]);
                        break;
                    }
                }
                string state = WorkerStateLabel(worker.WorkState);
                string pattern = L("UI_Strings", "crew_line");
                string line;
                try
                {
                    line = string.Format(pattern, worker.WorkerId, zoneName, worker.DeclaredCash, worker.ExpectedCashToday, worker.ExpectedCarsToday);
                }
                catch
                {
                    line = worker.WorkerId + " - " + zoneName + " - $" + worker.DeclaredCash;
                }
                sb.Append('\n').Append("  ").Append(line).Append(" [").Append(state).Append(']');
                if (worker.WorkState == WorkerWorkState.Slacking)
                {
                    string alertPattern = L("UI_Strings", "crew_slack_alert");
                    string alert;
                    try { alert = string.Format(alertPattern, zoneName); }
                    catch { alert = alertPattern; }
                    sb.Append('\n').Append("  ").Append(alert);
                }
            }
            return sb.ToString();
        }

        public bool TryReassignWorkerFromPhone(string workerId, string newZoneId)
        {
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindAnyObjectByType<EmpireRuntime>();
            if (runtime == null) return false;
            var worker = runtime.Roster.GetWorker(workerId);
            if (worker == null) return false;
            var oldZone = runtime.FindZone(worker.AssignedZoneId);
            var newZone = runtime.FindZone(newZoneId);
            if (oldZone == null || newZone == null) return false;
            bool ok = runtime.Roster.TryReassign(workerId, oldZone, newZone);
            if (ok) RefreshView();
            return ok;
        }

        public bool TryFireWorkerFromPhone(string workerId)
        {
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindAnyObjectByType<EmpireRuntime>();
            if (runtime == null) return false;
            var worker = runtime.Roster.GetWorker(workerId);
            if (worker == null) return false;
            var zone = runtime.FindZone(worker.AssignedZoneId);
            bool ok = runtime.Roster.FireWorker(workerId, zone);
            if (ok) RefreshView();
            return ok;
        }

        private void RefreshMessagesContent()
        {
            if (State.Messages.Count == 0)
            {
                contentText.text = L("UI_Strings", "phone_messages_empty");
                return;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < State.Messages.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(State.Messages[i].Sender).Append(": ").Append(L("UI_Strings", State.Messages[i].MessageKey));
            }
            contentText.text = sb.ToString();
        }

        private void RefreshMapContent()
        {
            var zones = FindObjectsByType<StreetZone>();
            if (zones != null && zones.Length > 0)
            {
                var survival = playerController != null ? playerController.GetComponent<SurvivalRuntime>() : null;
                if (survival == null) survival = FindAnyObjectByType<SurvivalRuntime>();
                int day = survival != null ? survival.CurrentDay : 1;
                RefreshNeighborhoodMap(zones, day);
                return;
            }
            string pattern = L("UI_Strings", "phone_map_hint");
            string pos = playerController != null ? playerController.transform.position.ToString("F0") : "(0, 0, 0)";
            contentText.text = pattern.StartsWith("[") ? pos : string.Format(pattern, pos);
        }

        public void RefreshNeighborhoodMap(IReadOnlyList<StreetZone> zones, int currentDay)
        {
            if (contentText == null) return;
            contentText.text = BuildNeighborhoodMapText(zones, currentDay);
        }

        public string BuildNeighborhoodMapText(IReadOnlyList<StreetZone> zones, int currentDay)
        {
            var sb = new StringBuilder();
            sb.Append(L("UI_Strings", "map_header"));
            string[] order = { "urbano", "estadio", "peligroso", "ricos" };
            for (int b = 0; b < order.Length; b++)
            {
                string barrio = order[b];
                sb.Append('\n').Append(L("UI_Strings", "neighborhood_" + barrio));
                if (barrio == "estadio" && StadiumEventCalendar.IsStadiumMatchDay(currentDay))
                {
                    sb.Append(" · ").Append(L("UI_Strings", "map_stadium_match_day"));
                }
                if (zones == null) continue;
                for (int i = 0; i < zones.Count; i++)
                {
                    var zone = zones[i];
                    if (zone == null) continue;
                    string zoneBarrio = zone.Config != null && !string.IsNullOrEmpty(zone.Config.NeighborhoodId)
                        ? zone.Config.NeighborhoodId
                        : "urbano";
                    if (zoneBarrio != barrio) continue;
                    string name = ZoneDisplayName(zone);
                    string state = ZoneStateLabel(zone);
                    sb.Append('\n').Append("  ").Append(name).Append(": ").Append(state);
                }
            }
            return sb.ToString();
        }

        private static string ZoneDisplayName(StreetZone zone)
        {
            string key = zone.ZoneId.StartsWith("zone_") ? zone.ZoneId : "zone_" + zone.ZoneId;
            string localized = L("UI_Strings", key);
            if (!localized.StartsWith("[")) return localized;
            if (zone.Config != null && zone.Config.DisplayName != null && !zone.Config.DisplayName.IsEmpty)
            {
                try
                {
                    string value = zone.Config.DisplayName.GetLocalizedString();
                    if (!string.IsNullOrEmpty(value)) return value;
                }
                catch
                {
                }
            }
            return zone.ZoneId;
        }

        private static string ZoneStateLabel(StreetZone zone)
        {
            if (zone.OwnerId == "Player") return L("UI_Strings", "map_zone_mine");
            if (zone.Config != null && zone.Config.AcquisitionMode == ZoneAcquisitionMode.CashPurchase)
            {
                string pattern = L("UI_Strings", "map_zone_for_sale");
                try
                {
                    return string.Format(pattern, zone.Config.PurchasePrice);
                }
                catch
                {
                    return pattern;
                }
            }
            return L("UI_Strings", "map_zone_leader");
        }

        private void RefreshSkillsContent()
        {
            var ordered = GetOrderedSkillNodes();
            if (ordered.Count == 0)
            {
                contentText.text = L("UI_Strings", "phone_no_skills");
                return;
            }
            _selectedSkillIndex = Mathf.Clamp(_selectedSkillIndex, 0, ordered.Count - 1);
            var sb = new StringBuilder();
            for (int i = 0; i < ordered.Count; i++)
            {
                var node = ordered[i];
                bool unlocked = progressionRuntime.SkillTree.IsUnlocked(node.SkillId);
                bool canUnlock = progressionRuntime.SkillTree.CanUnlock(node.SkillId);
                string mark = unlocked ? "[OK]" : (canUnlock ? "[+]" : "[ ]");
                string cursor = i == _selectedSkillIndex ? "> " : "  ";
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(cursor).Append(mark).Append(' ').Append(L("Skills_Strings", node.DisplayNameKey))
                  .Append(" (").Append(F("UI_Strings", "phone_skill_req", node.RequiredLevel, node.CostPoints)).Append(')');
            }
            contentText.text = sb.ToString();
        }

        private void RefreshStatsContent()
        {
            if (progressionRuntime == null || progressionRuntime.State == null)
            {
                contentText.text = L("UI_Strings", "phone_stats_hint");
                return;
            }
            string pattern = L("UI_Strings", "phone_stats_hint");
            var state = progressionRuntime.State;
            string baseLine = pattern.StartsWith("[")
                ? F("UI_Strings", "phone_stats_xp", state.Level, state.Xp)
                : string.Format(pattern, state.Level, state.Xp, state.SkillPoints);
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            int stashCash = bootstrap != null && bootstrap.TentStash != null ? bootstrap.TentStash.StoredCash : 0;
            contentText.text = $"{baseLine}\n{F("UI_Strings", "phone_stats_carpa", stashCash)}";
        }

        private string TabLabel(PhoneAppTab tab)
        {
            switch (tab)
            {
                case PhoneAppTab.Map: return L("UI_Strings", "phone_tab_map");
                case PhoneAppTab.Skills: return L("UI_Strings", "phone_tab_skills");
                case PhoneAppTab.Stats: return L("UI_Strings", "phone_tab_stats");
                case PhoneAppTab.Crew: return L("UI_Strings", "phone_tab_crew");
                default: return L("UI_Strings", "phone_tab_messages");
            }
        }

        private static string F(string table, string key, params object[] args)
        {
            string pattern = L(table, key);
            try
            {
                return string.Format(pattern, args);
            }
            catch
            {
                return pattern;
            }
        }

        private static string WeatherLabel(WeatherType weather)
        {
            switch (weather)
            {
                case WeatherType.Heatwave: return L("UI_Strings", "weather_heatwave");
                case WeatherType.Cold: return L("UI_Strings", "weather_cold");
                case WeatherType.Rain: return L("UI_Strings", "weather_rain");
                case WeatherType.Snow: return L("UI_Strings", "weather_snow");
                default: return L("UI_Strings", "weather_clear");
            }
        }

        private static string ObjectiveLabel(StreetJobObjectiveType objective)
        {
            switch (objective)
            {
                case StreetJobObjectiveType.ParkCars: return L("UI_Strings", "job_objective_park_cars");
                case StreetJobObjectiveType.CleanWindshields: return L("UI_Strings", "job_objective_clean_windshields");
                case StreetJobObjectiveType.ScratchCars: return L("UI_Strings", "job_objective_scratch_cars");
                case StreetJobObjectiveType.LootCars: return L("UI_Strings", "job_objective_loot_cars");
                case StreetJobObjectiveType.SellItems: return L("UI_Strings", "job_objective_sell_items");
                case StreetJobObjectiveType.ResolveBribe: return L("UI_Strings", "job_objective_resolve_bribe");
                case StreetJobObjectiveType.RemoveClamp: return L("UI_Strings", "job_objective_remove_clamp");
                default: return objective.ToString();
            }
        }

        private static string ContactDisplayName(string contactId)
        {
            switch (contactId)
            {
                case ContactTrustState.ContactElNegro: return "El Negro";
                case ContactTrustState.ContactLaBeba: return "La Beba";
                case ContactTrustState.ContactCaboSosa: return "El Cabo Sosa";
                default: return contactId ?? string.Empty;
            }
        }

        private static string TrustTierLabel(ContactTrustTier tier)
        {
            switch (tier)
            {
                case ContactTrustTier.Known: return L("UI_Strings", "trust_tier_known");
                case ContactTrustTier.Trusted: return L("UI_Strings", "trust_tier_trusted");
                case ContactTrustTier.InnerCircle: return L("UI_Strings", "trust_tier_inner_circle");
                default: return L("UI_Strings", "trust_tier_unknown");
            }
        }

        private static string WorkerStateLabel(WorkerWorkState state)
        {
            switch (state)
            {
                case WorkerWorkState.Slacking: return L("UI_Strings", "crew_state_slacking");
                case WorkerWorkState.Defending: return L("UI_Strings", "crew_state_defending");
                case WorkerWorkState.Idle: return L("UI_Strings", "crew_state_idle");
                default: return L("UI_Strings", "crew_state_working");
            }
        }

        private static string ZoneDisplayNameById(string zoneId, StreetZone[] zones)
        {
            if (string.IsNullOrEmpty(zoneId)) return string.Empty;
            if (zones != null)
            {
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] != null && zones[i].ZoneId == zoneId) return ZoneDisplayName(zones[i]);
                }
            }
            string key = zoneId.StartsWith("zone_") ? zoneId : "zone_" + zoneId;
            string localized = L("UI_Strings", key);
            return localized.StartsWith("[") ? zoneId : localized;
        }

        private static string L(string table, string key)
        {
            LocaleService locale = CoreServices.LocaleService;
            return locale != null ? locale.GetString(table, key) : $"[{table}:{key}]";
        }
    }
}
