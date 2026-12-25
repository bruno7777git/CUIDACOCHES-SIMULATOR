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
using Cuidacoches.Gameplay.Empire;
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
        [SerializeField] private ProgressionRuntime progressionRuntime;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Button unlockButton;

        private bool _subscribed;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private int _selectedSkillIndex;

        public BurnerPhoneState State { get; private set; } = new BurnerPhoneState();
        public Text ContentText => contentText;
        public int SelectedSkillIndex => _selectedSkillIndex;

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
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
            if (state != null) State = state;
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
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PhoneMessageReceivedEvent>(HandleMessageReceived);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame && State.IsOpen)
            {
                ClosePhone();
                return;
            }
            if (kb.tabKey.wasPressedThisFrame)
            {
                TogglePhone();
                return;
            }
            if (!State.IsOpen) return;
            if (kb.digit1Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Messages);
            else if (kb.digit2Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Map);
            else if (kb.digit3Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Skills);
            else if (kb.digit4Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Stats);
            else if (kb.digit5Key.wasPressedThisFrame) SelectTab(PhoneAppTab.Crew);

            if (State.ActiveTab == PhoneAppTab.Skills)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) MoveSkillSelection(-1);
                else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) MoveSkillSelection(1);
                else if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) UnlockSelectedSkill();
            }
        }

        public bool TogglePhone()
        {
            if (State.IsOpen)
            {
                ClosePhone();
                return false;
            }
            if (valetController == null && Application.isPlaying) valetController = FindFirstObjectByType<ValetDriveController>();
            if (cleaner == null && Application.isPlaying) cleaner = FindFirstObjectByType<WindshieldCleaner>();
            bool isValet = valetController != null && valetController.IsDriving;
            bool isCleaning = cleaner != null && cleaner.IsCleaning;
            bool isPaused = playerController != null && playerController.IsMovementLocked;
            return TogglePhone(isValet || isPaused, isCleaning);
        }

        public bool TogglePhone(bool isValetDriving, bool isCleaning)
        {
            if (State.IsOpen)
            {
                ClosePhone();
                return false;
            }
            if (!State.TryOpen(isValetDriving, isCleaning)) return false;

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

        public void SelectTab(PhoneAppTab tab)
        {
            State.SelectTab(tab);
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
            if (State.IsOpen && State.ActiveTab == PhoneAppTab.Messages) State.MarkMessagesRead();
            RefreshView();
        }

        private void RefreshView()
        {
            if (panel != null) panel.SetActive(State.IsOpen);
            RefreshHeader();
            RefreshContent();
            RefreshBadge();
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

        private void RefreshContent()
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
                : FindFirstObjectByType<EmpireRuntime>();
            contentText.text = BuildCrewText(runtime != null ? runtime.Roster : null);
        }

        /// <summary>Arma la vista Equipo: empleados, cuadra, caja declarada vs trafico esperado y alertas.</summary>
        public string BuildCrewText(WorkerRosterState roster)
        {
            var sb = new StringBuilder();
            sb.Append(L("UI_Strings", "crew_header"));
            if (roster == null || roster.Workers.Count == 0)
            {
                sb.Append('\n').Append(L("UI_Strings", "crew_empty"));
                return sb.ToString();
            }
            var zones = FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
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
                string state = worker.WorkState == WorkerWorkState.Slacking
                    ? L("UI_Strings", "crew_state_slacking")
                    : L("UI_Strings", "crew_state_working");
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
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindFirstObjectByType<EmpireRuntime>();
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
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindFirstObjectByType<EmpireRuntime>();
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
            var zones = FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
            if (zones != null && zones.Length > 0)
            {
                var survival = playerController != null ? playerController.GetComponent<SurvivalRuntime>() : null;
                if (survival == null) survival = FindFirstObjectByType<SurvivalRuntime>();
                int day = survival != null ? survival.CurrentDay : 1;
                RefreshNeighborhoodMap(zones, day);
                return;
            }
            string pattern = L("UI_Strings", "phone_map_hint");
            string pos = playerController != null ? playerController.transform.position.ToString("F0") : "(0, 0, 0)";
            contentText.text = pattern.StartsWith("[") ? pos : string.Format(pattern, pos);
        }

        /// <summary>Renders the 4 neighborhoods, 9 zones with ownership status and stadium day.</summary>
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
                    // fall through to raw id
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
                  .Append(" (Nv ").Append(node.RequiredLevel).Append(" · ").Append(node.CostPoints).Append(" pts)");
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
                ? $"Nv {state.Level} · {state.Xp} XP · {state.SkillPoints}"
                : string.Format(pattern, state.Level, state.Xp, state.SkillPoints);
            var bootstrap = FindFirstObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
            int stashCash = bootstrap != null && bootstrap.TentStash != null ? bootstrap.TentStash.StoredCash : 0;
            contentText.text = $"{baseLine}\nCarpa: ${stashCash}";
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

        private static string L(string table, string key)
        {
            LocaleService locale = CoreServices.LocaleService;
            return locale != null ? locale.GetString(table, key) : $"[{table}:{key}]";
        }
    }
}
