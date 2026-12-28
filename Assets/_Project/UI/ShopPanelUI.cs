using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Buy/Sell overlay for shops and the Kiosco Reducidor. Shows final prices (dirty surcharge
    /// and active discounts), accepts quick keys 1-7 and localizes every label and feedback line.
    /// </summary>
    public class ShopPanelUI : MonoBehaviour
    {
        [SerializeField] private Font uiFont;
        [SerializeField] private InputActionAsset inputActions;

        private readonly List<string> _buyRowLabels = new List<string>();
        private readonly List<string> _sellRowLabels = new List<string>();
        private RectTransform _panelRoot;
        private GameObject _backdropRoot;
        private Button _closeButton;
        private LocaleService _boundLocale;
        private RectTransform _buyRowsContainer;
        private RectTransform _sellRowsContainer;
        private GameObject _buySection;
        private GameObject _sellSection;
        private Text _titleText;
        private Text _moneyText;
        private Text _noticeText;
        private Text _feedbackText;
        private Button _buyTabButton;
        private Button _sellTabButton;
        private bool _built;
        private bool _isOpen;
        private bool _buyTabActive = true;
        private bool _subscribed;
        private ShopInteractable _shop;
        private WalletSystem _wallet;
        private InventoryBag _bag;
        private bool _isDirty;
        private LocaleService _locale;
        private InputAction _closeAction;
        private InputAction _pauseAction;
        private FirstPersonController _fps;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private WalletSystem _depWallet;
        private InventoryBag _depBag;
        private SurvivalRuntime _depSurvival;

        public bool IsOpen => _isOpen;
        public bool IsBuyTabActive => _buyTabActive;
        public Text TitleText => _titleText;
        public Text MoneyText => _moneyText;
        public Text NoticeText => _noticeText;
        public Text FeedbackText => _feedbackText;
        public IReadOnlyList<string> BuyRowLabels => _buyRowLabels;
        public IReadOnlyList<string> SellRowLabels => _sellRowLabels;
        public Button BuyTabButton => _buyTabButton;
        public Button SellTabButton => _sellTabButton;

        public void ConfigureDependencies(WalletSystem wallet, InventoryBag bag, SurvivalRuntime survival = null, InputActionAsset actions = null)
        {
            _depWallet = wallet;
            _depBag = bag;
            _depSurvival = survival;
            if (actions != null) BindInput(actions);
            SubscribeEvents();
        }

        public void SetLocaleService(LocaleService locale)
        {
            _locale = locale;
            BindLocale();
            if (_isOpen) RefreshUi();
        }

        private void BindLocale()
        {
            var target = _locale != null ? _locale : CoreServices.LocaleService;
            if (ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            if (_isOpen) RefreshUi();
        }

        public void BindInput(InputActionAsset actions)
        {
            inputActions = actions;
            if (actions == null)
            {
                _closeAction = null;
                _pauseAction = null;
                return;
            }
            var onFoot = actions.FindActionMap("OnFoot", false);
            _pauseAction = onFoot != null ? onFoot.FindAction("Pause", false) : null;
            var overlay = actions.FindActionMap("OverlayUI", false);
            _closeAction = overlay != null ? overlay.FindAction("Close", false) : null;
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                _subscribed = false;
                EventBus.Unsubscribe<ShopToggledEvent>(HandleShopToggled);
                EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
                EventBus.Unsubscribe<MoneyChangedEvent>(HandleMoneyChanged);
            }
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            if (_isOpen) RefreshUi();
        }

        private void HandleMoneyChanged(MoneyChangedEvent evt)
        {
            if (_isOpen) RefreshUi();
        }

        private void Update()
        {
            if (!_isOpen) return;
            if ((_closeAction != null && _closeAction.WasPressedThisFrame()) ||
                (_pauseAction != null && _pauseAction.WasPressedThisFrame()))
            {
                _fps?.SuppressPauseForCurrentFrame();
                Close();
            }
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ShopToggledEvent>(HandleShopToggled);
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Subscribe<MoneyChangedEvent>(HandleMoneyChanged);
        }

        private void HandleShopToggled(ShopToggledEvent evt)
        {
            if (!evt.IsOpen)
            {
                Close();
                return;
            }
            if (_depWallet == null || _depBag == null) return;
            var shop = ResolveShop(evt.ShopId);
            if (shop == null) return;
            bool dirty = _depSurvival != null && _depSurvival.Effects != null && _depSurvival.Effects.HasSmellDebuff;
            Open(shop, _depWallet, _depBag, dirty);
        }

        private static ShopInteractable ResolveShop(string shopId)
        {
            if (string.IsNullOrEmpty(shopId)) return null;
            var all = FindObjectsByType<ShopInteractable>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].ShopId == shopId) return all[i];
            }
            return null;
        }

        public void Open(ShopInteractable shop, WalletSystem wallet, InventoryBag bag, bool isDirty)
        {
            _shop = shop;
            _wallet = wallet;
            _bag = bag;
            _isDirty = isDirty;
            _buyTabActive = true;
            _feedbackMessage = string.Empty;
            EnsureBuilt();
            BindLocale();
            SubscribeEvents();
            _isOpen = true;
            if (Application.isPlaying && _fps == null) _fps = FindAnyObjectByType<FirstPersonController>();
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            if (_backdropRoot != null) _backdropRoot.SetActive(true);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            RefreshUi();
        }

        private void OnDisable()
        {
            if (_isOpen) Close();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_backdropRoot != null) _backdropRoot.SetActive(false);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
            EventBus.Publish(new ShopToggledEvent(false, _shop != null ? _shop.ShopId : string.Empty));
        }

        public void ShowBuyTab()
        {
            _buyTabActive = true;
            if (_isOpen) RefreshUi();
        }

        public void ShowSellTab()
        {
            _buyTabActive = false;
            if (_isOpen) RefreshUi();
        }

        public bool BuyAt(int catalogIndex)
        {
            if (_shop == null || _shop.Inventory == null || _shop.Inventory.Items == null) return false;
            var items = _shop.Inventory.Items;
            if (catalogIndex < 0 || catalogIndex >= items.Length) return false;
            var item = items[catalogIndex];
            if (item == null) return false;

            bool ok = _shop.TryBuyItem(item, _wallet, _bag, _isDirty);
            if (ok)
            {
                _feedbackMessage = Format("shop_feedback_bought", ShortName(item), 1);
            }
            else
            {
                if (_bag != null && !_bag.CanAdd(item, 1)) _feedbackMessage = Loc("shop_feedback_bag_full");
                else
                {
                    int price = _shop.GetBuyPrice(item, _isDirty);
                    if (_wallet == null || _wallet.Balance < price) _feedbackMessage = Loc("shop_feedback_no_money");
                    else _feedbackMessage = Loc("shop_feedback_cannot_buy", "No se puede comprar");
                }
            }
            if (_isOpen) RefreshUi();
            return ok;
        }

        public bool SellAt(int bagSlotIndex)
        {
            if (_shop == null || _bag == null || bagSlotIndex < 0 || bagSlotIndex >= _bag.Slots.Count) return false;
            var slot = _bag.Slots[bagSlotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            var item = slot.Item;
            int price = _shop.GetSellPrice(item);

            bool ok = _shop.TrySellAtSlot(bagSlotIndex, 1, _wallet, _bag);
            _feedbackMessage = ok
                ? Format("shop_feedback_sold", ShortName(item), 1, price)
                : Loc("shop_feedback_cannot_sell");
            if (_isOpen) RefreshUi();
            return ok;
        }

        public int SellAllStolen()
        {
            if (_shop == null || _wallet == null || _bag == null) return 0;
            int before = _wallet.Balance;
            int sold = _shop.TrySellAllStolen(_wallet, _bag);
            int revenue = _wallet.Balance - before;
            _feedbackMessage = sold > 0
                ? Format("shop_feedback_sold_all", revenue)
                : Loc("shop_feedback_cannot_sell");
            if (_isOpen) RefreshUi();
            return sold;
        }

        private string _feedbackMessage = string.Empty;

        private void RefreshUi()
        {
            if (!_built) return;
            string shopId = _shop != null ? _shop.ShopId : string.Empty;
            _titleText.text = Loc(ShopTitleKey(shopId));
            _moneyText.text = _wallet != null ? Format("shop_money", _wallet.Balance) : Format("shop_money", 0);

            string notice = string.Empty;
            if (_isDirty) notice = Loc("shop_dirty_warning");
            else if (_shop != null && _shop.HasActiveDiscount) notice = Loc("shop_discount_active");
            _noticeText.text = notice;
            _feedbackText.text = _feedbackMessage;

            if (_buyTabButton != null && _buyTabButton.GetComponentInChildren<Text>() != null)
                _buyTabButton.GetComponentInChildren<Text>().text = Loc("shop_tab_buy");
            if (_sellTabButton != null && _sellTabButton.GetComponentInChildren<Text>() != null)
                _sellTabButton.GetComponentInChildren<Text>().text = Loc("shop_tab_sell");
            if (_closeButton != null && _closeButton.GetComponentInChildren<Text>() != null)
                _closeButton.GetComponentInChildren<Text>().text = Loc("shop_close", "Cerrar");

            _buySection.SetActive(_buyTabActive);
            _sellSection.SetActive(!_buyTabActive);
            RebuildBuyRows();
            RebuildSellRows();
        }

        private static string ShopTitleKey(string shopId)
        {
            if (shopId == "feria") return "shop_title_feria";
            if (shopId == "contacto") return "shop_title_contacto";
            if (shopId == "kiosco_reducidor") return "shop_title_reducidor";
            return "shop_title_almacen";
        }

        private void RebuildBuyRows()
        {
            ClearChildren(_buyRowsContainer);
            _buyRowLabels.Clear();
            if (_shop == null || _shop.Inventory == null || _shop.Inventory.Items == null)
            {
                CreateRowText(_buyRowsContainer, Loc("inventory_empty"), 0f);
                return;
            }
            var items = _shop.Inventory.Items;
            int row = 0;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null) continue;
                int price = _shop.GetBuyPrice(item, _isDirty);
                string label = $"{ShortName(item)}  ${price}";
                _buyRowLabels.Add(label);
                var rowGo = CreateRowRoot(_buyRowsContainer, $"BuyRow_{i}", row * 30f, 520f);
                var text = CreateRowText(rowGo.transform, label, 0f);
                text.rectTransform.sizeDelta = new Vector2(360f, 26f);
                text.alignment = TextAnchor.MiddleLeft;
                int captured = i;
                CreateActionButton(rowGo.transform, "BuyButton", Loc("shop_buy_button"), new Vector2(190f, 0f), new Vector2(110f, 24f), () => BuyAt(captured));
                row++;
            }
            if (row == 0) CreateRowText(_buyRowsContainer, Loc("inventory_empty"), 0f);
            _buyRowsContainer.sizeDelta = new Vector2(_buyRowsContainer.sizeDelta.x, Mathf.Max(240f, row * 30f + 16f));
        }

        private void RebuildSellRows()
        {
            ClearChildren(_sellRowsContainer);
            _sellRowLabels.Clear();
            if (_bag == null)
            {
                CreateRowText(_sellRowsContainer, Loc("inventory_empty"), 0f);
                return;
            }
            int row = 0;
            for (int i = 0; i < _bag.Slots.Count; i++)
            {
                var slot = _bag.Slots[i];
                if (slot == null || slot.Item == null || slot.Count <= 0) continue;
                int price = _shop != null ? _shop.GetSellPrice(slot.Item) : 0;
                if (price <= 0) continue;
                string label = Format(Loc("shop_sell_row_price", "{0} x{1}  ${2} c/u"), ShortName(slot.Item), slot.Count, price);
                _sellRowLabels.Add(label);
                var rowGo = CreateRowRoot(_sellRowsContainer, $"SellRow_{i}", row * 30f, 520f);
                var text = CreateRowText(rowGo.transform, label, 0f);
                text.rectTransform.sizeDelta = new Vector2(360f, 26f);
                text.alignment = TextAnchor.MiddleLeft;
                int captured = i;
                CreateActionButton(rowGo.transform, "SellButton", Loc("shop_sell_button"), new Vector2(190f, 0f), new Vector2(110f, 24f), () => SellAt(captured));
                row++;
            }
            if (row == 0)
            {
                CreateRowText(_sellRowsContainer, Loc("inventory_empty"), 0f);
            }
            else if (_shop != null && _shop.Inventory != null && _shop.Inventory.AcceptsStolenGoods)
            {
                CreateActionButton(_sellRowsContainer, "SellAllButton", Loc("shop_sell_all"), new Vector2(190f, -(row * 30f) - 16f), new Vector2(150f, 28f), () => SellAllStolen());
            }
            _sellRowsContainer.sizeDelta = new Vector2(_sellRowsContainer.sizeDelta.x, Mathf.Max(240f, row * 30f + 48f));
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _backdropRoot = CreateModalBackdrop();
            var panelGo = new GameObject("ShopPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            panelGo.transform.SetAsLastSibling();
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(620f, 470f);
            var bg = panelGo.AddComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetChalkboardSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.12f, 0.17f, 0.16f, 0.98f);
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -8f);

            // Masking tape strips pinning neighborhood shop chalkboard
            var tapeL = new GameObject("ShopTapeL", typeof(RectTransform));
            tapeL.transform.SetParent(panelGo.transform, false);
            var tlRt = tapeL.GetComponent<RectTransform>();
            tlRt.anchorMin = new Vector2(0f, 1f); tlRt.anchorMax = new Vector2(0f, 1f);
            tlRt.anchoredPosition = new Vector2(20f, -8f); tlRt.sizeDelta = new Vector2(82f, 20f);
            tlRt.localRotation = Quaternion.Euler(0f, 0f, 26f);
            var tlImg = tapeL.AddComponent<Image>(); tlImg.sprite = ProceduralUiSprites.GetDuctTapeSprite(); tlImg.color = new Color(0.84f, 0.76f, 0.56f, 0.88f); tlImg.raycastTarget = false;

            var tapeR = new GameObject("ShopTapeR", typeof(RectTransform));
            tapeR.transform.SetParent(panelGo.transform, false);
            var trRt = tapeR.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f); trRt.anchorMax = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-20f, -8f); trRt.sizeDelta = new Vector2(82f, 20f);
            trRt.localRotation = Quaternion.Euler(0f, 0f, -26f);
            var trImg = tapeR.AddComponent<Image>(); trImg.sprite = ProceduralUiSprites.GetDuctTapeSprite(); trImg.color = new Color(0.84f, 0.76f, 0.56f, 0.88f); trImg.raycastTarget = false;

            _titleText = CreateText(panelGo.transform, "Title", string.Empty, new Vector2(0f, 210f), new Vector2(420f, 30f), 22, font, new Color(1f, 0.85f, 0.25f));
            _moneyText = CreateText(panelGo.transform, "Money", string.Empty, new Vector2(0f, 180f), new Vector2(420f, 24f), 16, font, new Color(0.75f, 0.95f, 0.65f));
            _noticeText = CreateText(panelGo.transform, "Notice", string.Empty, new Vector2(0f, 158f), new Vector2(560f, 22f), 13, font, new Color(1f, 0.65f, 0.35f));

            _buyTabButton = CreateActionButton(panelGo.transform, "BuyTabButton", "COMPRAR", new Vector2(-120f, 128f), new Vector2(180f, 28f), ShowBuyTab);
            _sellTabButton = CreateActionButton(panelGo.transform, "SellTabButton", "VENDER", new Vector2(120f, 128f), new Vector2(180f, 28f), ShowSellTab);

            var buySectionGo = new GameObject("BuySection", typeof(RectTransform));
            buySectionGo.layer = panelGo.layer;
            buySectionGo.transform.SetParent(panelGo.transform, false);
            _buySection = buySectionGo;
            var buyRt = buySectionGo.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0.5f, 0.5f);
            buyRt.anchorMax = new Vector2(0.5f, 0.5f);
            buyRt.pivot = new Vector2(0.5f, 0.5f);
            buyRt.anchoredPosition = new Vector2(0f, -20f);
            buyRt.sizeDelta = new Vector2(560f, 240f);
            var buyBg = buySectionGo.AddComponent<Image>();
            buyBg.sprite = ProceduralUiSprites.GetRoundedRect(12);
            buyBg.type = Image.Type.Sliced;
            buyBg.color = new Color(0.06f, 0.09f, 0.09f, 0.90f);
            buySectionGo.AddComponent<RectMask2D>();
            var buyScroll = buySectionGo.AddComponent<ScrollRect>();
            buyScroll.horizontal = false;
            buyScroll.vertical = true;
            buyScroll.scrollSensitivity = 26f;
            buyScroll.viewport = buyRt;
            _buyRowsContainer = CreateRowsContainer(buySectionGo.transform, "BuyRows", new Vector2(0f, 118f));
            buyScroll.content = _buyRowsContainer;

            var sellSectionGo = new GameObject("SellSection", typeof(RectTransform));
            sellSectionGo.layer = panelGo.layer;
            sellSectionGo.transform.SetParent(panelGo.transform, false);
            _sellSection = sellSectionGo;
            var sellRt = sellSectionGo.GetComponent<RectTransform>();
            sellRt.anchorMin = new Vector2(0.5f, 0.5f);
            sellRt.anchorMax = new Vector2(0.5f, 0.5f);
            sellRt.pivot = new Vector2(0.5f, 0.5f);
            sellRt.anchoredPosition = new Vector2(0f, -20f);
            sellRt.sizeDelta = new Vector2(560f, 240f);
            var sellBg = sellSectionGo.AddComponent<Image>();
            sellBg.sprite = ProceduralUiSprites.GetRoundedRect(12);
            sellBg.type = Image.Type.Sliced;
            sellBg.color = new Color(0.06f, 0.09f, 0.09f, 0.90f);
            sellSectionGo.AddComponent<RectMask2D>();
            var sellScroll = sellSectionGo.AddComponent<ScrollRect>();
            sellScroll.horizontal = false;
            sellScroll.vertical = true;
            sellScroll.scrollSensitivity = 26f;
            sellScroll.viewport = sellRt;
            _sellRowsContainer = CreateRowsContainer(sellSectionGo.transform, "SellRows", new Vector2(0f, 118f));
            sellScroll.content = _sellRowsContainer;

            _feedbackText = CreateText(panelGo.transform, "Feedback", string.Empty, new Vector2(0f, -180f), new Vector2(560f, 24f), 14, font, new Color(0.95f, 0.9f, 0.55f));
            _closeButton = CreateActionButton(panelGo.transform, "CloseButton", Loc("shop_close", "Cerrar"), new Vector2(0f, -215f), new Vector2(130f, 28f), Close);

            _panelRoot.gameObject.SetActive(false);
        }

        private static RectTransform CreateRowsContainer(Transform parent, string name, Vector2 anchoredPos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(560f, 240f);
            return rt;
        }

        private static RectTransform CreateRowRoot(Transform parent, string name, float y, float width)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(width, 28f);
            return rt;
        }

        private static Text CreateRowText(Transform parent, string content, float y)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("RowText", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(560f, 26f);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = 14;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static Button CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Action onClick)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = new Color(0.18f, 0.2f, 0.28f, 0.95f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 13;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 anchoredPos, Vector2 size, int fontSize, Font font, Color color)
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

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.transform.SetParent(null, false);
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private GameObject CreateModalBackdrop()
        {
            var go = new GameObject("ShopModalBackdrop", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.55f);
            img.raycastTarget = true;
            go.SetActive(false);
            return go;
        }

        private string Loc(string key, string fallback = null)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return fallback ?? key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? (fallback ?? key) : value;
        }

        private string Format(string key, params object[] args)
        {
            string pattern = Loc(key);
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static string ShortName(ItemSO item)
        {
            if (item == null) return string.Empty;
            try
            {
                if (item.DisplayName != null && !item.DisplayName.IsEmpty)
                {
                    string localized = item.DisplayName.GetLocalizedString();
                    if (!string.IsNullOrEmpty(localized)) return localized;
                }
            }
            catch
            {
                // Localization tables unavailable; fall back to human-readable label.
            }
            return FriendlyItemFallback(item.Id);
        }

        private static string FriendlyItemFallback(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            var loc = CoreServices.LocaleService;
            bool es = loc == null || string.IsNullOrEmpty(loc.CurrentLocaleCode) || !loc.CurrentLocaleCode.StartsWith("en", StringComparison.OrdinalIgnoreCase);
            switch (id)
            {
                case "reflective_vest": return es ? "Chaleco Reflectante (+20% propina)" : "Reflective Vest (+20% tips)";
                case "flashlight": return es ? "Linterna de Mano" : "Handheld Flashlight";
                case "cleaning_kit": return es ? "Trapo y Balde" : "Rag & Bucket Kit";
                case "poncho": return es ? "Poncho Impermeable" : "Waterproof Poncho";
                case "burner_phone": return es ? "Celular Liberado" : "Burner Phone";
                case "tent_kit": return es ? "Carpa Plegable" : "Foldable Tent";
                case "tent_extra_stash": return es ? "Mejora Carpa: Baúl +12 Slots" : "Tent Upgrade: +12 Stash Slots";
                case "tent_padlock": return es ? "Mejora Carpa: Candado Reforzado" : "Tent Upgrade: Heavy Padlock";
                case "tent_mattress": return es ? "Mejora Carpa: Colchón Térmico" : "Tent Upgrade: Thermal Mattress";
                default: return id;
            }
        }
    }
}
