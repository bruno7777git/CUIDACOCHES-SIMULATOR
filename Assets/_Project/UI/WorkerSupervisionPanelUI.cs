using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Panel compacto de supervision fisica al hablar con un empleado: muestra caja declarada
    /// contra trafico esperado y ofrece Cobrar, Apurar, Reclamar afano y Despedir.
    /// </summary>
    public class WorkerSupervisionPanelUI : MonoBehaviour
    {
        [SerializeField] private Font uiFont;

        private RectTransform _panelRoot;
        private Text _titleText;
        private Text _reportText;
        private Text _noticeText;
        private ActionButtonRef _collectButton;
        private ActionButtonRef _scoldButton;
        private ActionButtonRef _confrontButton;
        private ActionButtonRef _fireButton;
        private ActionButtonRef _closeButton;
        private LocaleService _boundLocale;
        private bool _built;
        private bool _isOpen;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private Cuidacoches.Gameplay.Player.FirstPersonController _fps;
        private WorkerRecord _record;
        private HiredWorkerAI _workerAi;
        private WorkerSupervisionService _service;
        private WalletSystem _wallet;
        private EmpireRuntime _runtime;
        private LocaleService _locale;

        public bool IsOpen => _isOpen;
        public WorkerRecord CurrentRecord => _record;
        public string NoticeText => _noticeText != null ? _noticeText.text : string.Empty;

        public void Configure(
            LocaleService locale = null,
            WalletSystem wallet = null,
            EmpireRuntime runtime = null,
            WorkerSupervisionService service = null)
        {
            if (locale != null) _locale = locale;
            if (wallet != null) _wallet = wallet;
            if (runtime != null) _runtime = runtime;
            if (service != null) _service = service;
            BindLocale();
        }

        private void BindLocale()
        {
            var target = _locale != null ? _locale : CoreServices.LocaleService;
            if (object.ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshLocalizedTexts();
            if (_isOpen) RefreshReport();
        }

        private void Awake()
        {
            EnsureBuilt();
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
        }

        private void ResolveDependencies()
        {
            if (_runtime == null) _runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindAnyObjectByType<EmpireRuntime>();
            if (_wallet == null)
            {
                var bootstrap = FindAnyObjectByType<GameBootstrap>();
                if (bootstrap != null) _wallet = bootstrap.Wallet;
            }
            if (_service == null) _service = _runtime != null ? _runtime.Supervision : new WorkerSupervisionService();
            if (_locale == null) _locale = CoreServices.LocaleService;
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (_workerAi != null && _workerAi.IsSkimFightActive)
            {
                Close();
                return;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                _fps?.SuppressPauseForCurrentFrame();
                Close();
            }
        }

        public void Open(WorkerRecord record, HiredWorkerAI workerAi = null)
        {
            EnsureBuilt();
            _record = record;
            _workerAi = workerAi;
            ResolveDependencies();
            BindLocale();
            RefreshLocalizedTexts();
            _isOpen = true;
            if (Application.isPlaying && _fps == null) _fps = FindAnyObjectByType<Cuidacoches.Gameplay.Player.FirstPersonController>();
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            if (_noticeText != null) _noticeText.text = string.Empty;
            RefreshReport();
        }

        private void OnDisable()
        {
            if (_isOpen) Close();
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        private void OnDestroy()
        {
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
        }

        public void Collect()
        {
            if (_record == null) return;
            ResolveDependencies();
            int paid = _service.CollectDeclaredCash(_record, _wallet);
            string pattern = Loc("toast_worker_collected");
            SetNotice(paid > 0 ? pattern + " +$" + paid : Loc("toast_worker_collected") + " $0");
            RefreshReport();
        }

        public void Scold()
        {
            if (_record == null) return;
            ResolveDependencies();
            float hour = _runtime != null ? _runtime.CurrentGameTimeHours : Time.time;
            _service.ScoldWorker(_record, hour);
            if (_workerAi != null) _workerAi.SyncFromRecord(_record);
            SetNotice(Loc("toast_worker_scolded"));
            RefreshReport();
        }

        public void Confront()
        {
            if (_record == null) return;
            ResolveDependencies();
            var zone = _runtime != null ? _runtime.FindZone(_record.AssignedZoneId) : null;
            var result = _service.ConfrontSkimming(_record, _wallet, Random.value, _runtime != null ? _runtime.Roster : null, zone);
            if (result.Outcome == SkimmingConfrontationOutcome.Recovered)
            {
                SetNotice(Loc("toast_worker_skim_recovered") + " +$" + result.RecoveredAmount);
            }
            else if (result.Outcome == SkimmingConfrontationOutcome.FightStarted)
            {
                SetNotice(Loc("toast_worker_fight_started"));
                if (_workerAi != null)
                {
                    _workerAi.BeginSkimFight();
                }
                else
                {
                    _record.WorkState = WorkerWorkState.Defending;
                }
                RefreshReport();
                Close();
                return;
            }
            else
            {
                SetNotice(Loc("toast_worker_false_accusation"));
                if (result.WorkerQuit)
                {
                    FireInternal();
                    Close();
                    return;
                }
            }
            RefreshReport();
        }

        public void Fire()
        {
            if (_record == null) return;
            ResolveDependencies();
            FireInternal();
            Close();
        }

        private void FireInternal()
        {
            if (_record == null) return;
            ResolveDependencies();
            if (_runtime != null)
            {
                var zone = _runtime.FindZone(_record.AssignedZoneId);
                _runtime.Roster.FireWorker(_record.WorkerId, zone);
            }
            _record = null;
            _workerAi = null;
        }

        private void RefreshReport()
        {
            if (_reportText == null) return;
            if (_record == null)
            {
                _reportText.text = string.Empty;
                return;
            }
            string state = WorkerStateLabel(_record.WorkState);
            string pattern = Loc("panel_worker_report");
            try
            {
                _reportText.text = string.Format(pattern, _record.DeclaredCash, _record.ExpectedCashToday, _record.ExpectedCarsToday, state);
            }
            catch
            {
                _reportText.text = _record.WorkerId + " - $" + _record.DeclaredCash + " / $" + _record.ExpectedCashToday;
            }
        }

        private void SetNotice(string text)
        {
            if (_noticeText != null) _noticeText.text = text ?? string.Empty;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("SupervisionPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            panelGo.transform.SetAsLastSibling();
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(560f, 300f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.08f, 0.11f, 0.95f);

            _titleText = CreateText(panelGo.transform, "Title", Loc("panel_worker_title"), new Vector2(0f, 125f), new Vector2(520f, 30f), 20, font, new Color(1f, 0.85f, 0.25f));
            _reportText = CreateText(panelGo.transform, "Report", string.Empty, new Vector2(0f, 82f), new Vector2(520f, 44f), 13, font, new Color(0.88f, 0.92f, 0.97f));
            _noticeText = CreateText(panelGo.transform, "Notice", string.Empty, new Vector2(0f, 45f), new Vector2(520f, 24f), 13, font, new Color(1f, 0.65f, 0.35f));

            _collectButton = CreateActionButton(panelGo.transform, "CollectButton", Loc("action_collect"), new Vector2(-135f, 5f), new Vector2(240f, 34f), Collect);
            _scoldButton = CreateActionButton(panelGo.transform, "ScoldButton", Loc("action_scold"), new Vector2(135f, 5f), new Vector2(240f, 34f), Scold);
            _confrontButton = CreateActionButton(panelGo.transform, "ConfrontButton", Loc("action_confront"), new Vector2(-135f, -40f), new Vector2(240f, 34f), Confront);
            _fireButton = CreateActionButton(panelGo.transform, "FireButton", Loc("action_fire"), new Vector2(135f, -40f), new Vector2(240f, 34f), Fire);
            _closeButton = CreateActionButton(panelGo.transform, "CloseButton", Loc("action_close"), new Vector2(0f, -95f), new Vector2(180f, 30f), Close);
            RefreshLocalizedTexts();
        }

        private void RefreshLocalizedTexts()
        {
            if (_titleText != null) _titleText.text = Loc("panel_worker_title");
            if (_collectButton != null && _collectButton.Label != null) _collectButton.Label.text = Loc("action_collect");
            if (_scoldButton != null && _scoldButton.Label != null) _scoldButton.Label.text = Loc("action_scold");
            if (_confrontButton != null && _confrontButton.Label != null) _confrontButton.Label.text = Loc("action_confront");
            if (_fireButton != null && _fireButton.Label != null) _fireButton.Label.text = Loc("action_fire");
            if (_closeButton != null && _closeButton.Label != null) _closeButton.Label.text = Loc("action_close");
        }

        private string WorkerStateLabel(WorkerWorkState state)
        {
            switch (state)
            {
                case WorkerWorkState.Slacking: return Loc("crew_state_slacking");
                case WorkerWorkState.Defending: return Loc("crew_state_defending");
                case WorkerWorkState.Idle: return Loc("crew_state_idle");
                default: return Loc("crew_state_working");
            }
        }

        public static WorkerSupervisionPanelUI CreateRuntimeInstance()
        {
            var existing = FindAnyObjectByType<WorkerSupervisionPanelUI>();
            if (existing != null) return existing;
            var canvas = FindAnyObjectByType<Canvas>();
            var go = new GameObject("WorkerSupervisionPanelUI", typeof(RectTransform));
            if (canvas != null)
            {
                go.layer = canvas.gameObject.layer;
                go.transform.SetParent(canvas.transform, false);
            }
            return go.AddComponent<WorkerSupervisionPanelUI>();
        }

        private ActionButtonRef CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(10);
            img.type = Image.Type.Sliced;
            img.color = new Color(0.17f, 0.21f, 0.29f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var text = CreateText(go.transform, "Label", label, Vector2.zero, size, 13, uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), Color.white);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return new ActionButtonRef { Button = button, Label = text };
        }

        private sealed class ActionButtonRef
        {
            public Button Button;
            public Text Label;
        }

        private Text CreateText(Transform parent, string name, string content, Vector2 anchoredPos, Vector2 size, int fontSize, Font font, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private string Loc(string key)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? key : value;
        }
    }
}
