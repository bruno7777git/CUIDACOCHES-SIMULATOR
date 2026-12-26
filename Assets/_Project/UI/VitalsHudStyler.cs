using UnityEngine;
using UnityEngine.UI;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Estiliza automáticamente las barras de HP y Stamina con estética unificada al celular
    /// (#141923 pizarra oscura redondeada, íconos corazón/rayo, relleno con brillo superior y texto numérico).
    /// </summary>
    public class VitalsHudStyler : MonoBehaviour
    {
        public static readonly Color PanelSlateColor = new Color(0.078f, 0.098f, 0.137f, 0.94f);
        public static readonly Color BarTrackColor = new Color(0.051f, 0.067f, 0.094f, 0.96f);
        public static readonly Color HpAccentColor = new Color(0.20f, 0.86f, 0.48f, 1f);
        public static readonly Color StAccentColor = new Color(0.95f, 0.72f, 0.16f, 1f);
        public static readonly Color CriticalColor = new Color(1f, 0.22f, 0.18f, 1f);

        [SerializeField] private Text hpValueText;
        [SerializeField] private Text stValueText;
        [SerializeField] private Image hpIconImage;
        [SerializeField] private Image stIconImage;

        private Image _styledHpFill;
        private Image _styledStFill;

        public Text HpValueText => hpValueText;
        public Text StValueText => stValueText;
        public Image HpIconImage => hpIconImage;
        public Image StIconImage => stIconImage;

        public static VitalsHudStyler ApplyToBars(Component owner, Image hpFill, Image stFill)
        {
            if (owner == null) return null;
            var styler = owner.GetComponent<VitalsHudStyler>();
            if (styler == null) styler = owner.gameObject.AddComponent<VitalsHudStyler>();
            styler.StyleBars(hpFill, stFill);
            return styler;
        }

        public void StyleBars(Image hpFill, Image stFill)
        {
            if (hpFill != null && (_styledHpFill != hpFill || hpValueText == null))
            {
                _styledHpFill = hpFill;
                StyleSingleBar(hpFill, "HP", ProceduralUiSprites.GetHeartIcon(), HpAccentColor, ref hpIconImage, ref hpValueText);
            }
            if (stFill != null && (_styledStFill != stFill || stValueText == null))
            {
                _styledStFill = stFill;
                StyleSingleBar(stFill, "ST", ProceduralUiSprites.GetBoltIcon(), StAccentColor, ref stIconImage, ref stValueText);
            }
        }

        public void UpdateReadout(float hp, float maxHp, bool hpCritical, float st, float maxSt, bool stCritical)
        {
            int curHp = Mathf.Clamp(Mathf.RoundToInt(hp), 0, Mathf.Max(1, Mathf.RoundToInt(maxHp)));
            int capHp = Mathf.Max(1, Mathf.RoundToInt(maxHp));
            int curSt = Mathf.Clamp(Mathf.RoundToInt(st), 0, Mathf.Max(1, Mathf.RoundToInt(maxSt)));
            int capSt = Mathf.Max(1, Mathf.RoundToInt(maxSt));

            if (hpValueText != null)
            {
                hpValueText.text = $"HP {curHp}/{capHp}";
                hpValueText.color = hpCritical ? new Color(1f, 0.72f, 0.68f, 1f) : new Color(0.95f, 0.97f, 1f, 0.98f);
            }
            if (hpIconImage != null)
            {
                hpIconImage.color = hpCritical ? CriticalColor : HpAccentColor;
            }
            if (stValueText != null)
            {
                stValueText.text = $"ST {curSt}/{capSt}";
                stValueText.color = stCritical ? new Color(1f, 0.78f, 0.68f, 1f) : new Color(0.95f, 0.97f, 1f, 0.98f);
            }
            if (stIconImage != null)
            {
                stIconImage.color = stCritical ? CriticalColor : StAccentColor;
            }
        }

        private static void StyleSingleBar(
            Image fillImg,
            string prefix,
            Sprite iconSprite,
            Color accentColor,
            ref Image iconOut,
            ref Text valueOut)
        {
            fillImg.sprite = ProceduralUiSprites.GetBarFillSprite();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.raycastTarget = false;

            var parent = fillImg.transform.parent;
            bool parentIsTrack = parent != null && parent.name == "Track" &&
                                 parent.parent != null && parent.parent.GetComponent<Canvas>() == null;
            Transform frameTransform = parentIsTrack ? parent.parent :
                (parent != null && parent.GetComponent<Canvas>() == null ? parent : null);
            bool hasDedicatedContainer = frameTransform != null;
            Transform iconHost = hasDedicatedContainer ? frameTransform : fillImg.transform;
            Transform labelHost = parentIsTrack ? parent : (hasDedicatedContainer ? frameTransform : fillImg.transform);

            if (hasDedicatedContainer)
            {
                if (parentIsTrack)
                {
                    var oldLabel = frameTransform.Find("Label");
                    if (oldLabel != null) oldLabel.gameObject.SetActive(false);

                    frameTransform.localRotation = Quaternion.identity;

                    var frameRt = frameTransform.GetComponent<RectTransform>();
                    if (frameRt != null)
                    {
                        float targetW = Mathf.Max(frameRt.sizeDelta.x, 224f);
                        float targetH = Mathf.Max(frameRt.sizeDelta.y, 42f);
                        frameRt.sizeDelta = new Vector2(targetW, targetH);
                    }

                    var trackRt = parent.GetComponent<RectTransform>();
                    if (trackRt != null)
                    {
                        trackRt.anchorMin = new Vector2(0f, 0.5f);
                        trackRt.anchorMax = new Vector2(0f, 0.5f);
                        trackRt.pivot = new Vector2(0f, 0.5f);
                        trackRt.anchoredPosition = new Vector2(34f, 0f);
                        trackRt.sizeDelta = new Vector2(180f, 22f);
                    }

                    var trackImg = parent.GetComponent<Image>();
                    if (trackImg != null)
                    {
                        trackImg.sprite = ProceduralUiSprites.GetRoundedRect(10);
                        trackImg.type = Image.Type.Sliced;
                        trackImg.color = BarTrackColor;
                        trackImg.raycastTarget = false;
                    }

                    var fillRt = fillImg.rectTransform;
                    if (fillRt != null)
                    {
                        fillRt.anchorMin = Vector2.zero;
                        fillRt.anchorMax = Vector2.one;
                        fillRt.offsetMin = Vector2.zero;
                        fillRt.offsetMax = Vector2.zero;
                    }
                }

                var frameImg = frameTransform.GetComponent<Image>();
                if (frameImg != null)
                {
                    frameImg.sprite = ProceduralUiSprites.GetBarFrameSprite();
                    frameImg.type = Image.Type.Sliced;
                    frameImg.color = PanelSlateColor;
                    frameImg.raycastTarget = false;
                }
                var shadow = frameTransform.GetComponent<Shadow>();
                if (shadow == null) shadow = frameTransform.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = new Vector2(0f, -2f);
            }

            // Icono corazón / rayo a la izquierda
            string iconName = $"CrotoIcon_{prefix}";
            var existingIcon = iconHost.Find(iconName);
            GameObject iconGo;
            if (existingIcon != null)
            {
                iconGo = existingIcon.gameObject;
            }
            else
            {
                iconGo = new GameObject(iconName, typeof(RectTransform));
                iconGo.layer = iconHost.gameObject.layer;
                iconGo.transform.SetParent(iconHost, false);
            }
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            if (parentIsTrack)
            {
                iconRt.anchoredPosition = new Vector2(8f, 0f);
                iconRt.sizeDelta = new Vector2(20f, 20f);
            }
            else
            {
                iconRt.anchoredPosition = hasDedicatedContainer ? new Vector2(5f, 0f) : new Vector2(-22f, 0f);
                iconRt.sizeDelta = new Vector2(18f, 18f);
            }
            iconOut = iconGo.GetComponent<Image>();
            if (iconOut == null) iconOut = iconGo.AddComponent<Image>();
            iconOut.sprite = iconSprite;
            iconOut.preserveAspect = true;
            iconOut.color = accentColor;
            iconOut.raycastTarget = false;

            // Etiqueta numérica HP 85/100 / ST 100/100
            string labelName = $"CrotoValue_{prefix}";
            var existingLabel = labelHost.Find(labelName);
            GameObject labelGo;
            if (existingLabel != null)
            {
                labelGo = existingLabel.gameObject;
            }
            else
            {
                labelGo = new GameObject(labelName, typeof(RectTransform));
                labelGo.layer = labelHost.gameObject.layer;
                labelGo.transform.SetParent(labelHost, false);
            }
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            if (parentIsTrack)
            {
                lrt.offsetMin = new Vector2(6f, 0f);
                lrt.offsetMax = new Vector2(-6f, 0f);
            }
            else
            {
                lrt.offsetMin = hasDedicatedContainer ? new Vector2(26f, 0f) : new Vector2(4f, 0f);
                lrt.offsetMax = new Vector2(-6f, 0f);
            }
            valueOut = labelGo.GetComponent<Text>();
            if (valueOut == null) valueOut = labelGo.AddComponent<Text>();
            valueOut.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            valueOut.fontSize = 11;
            valueOut.fontStyle = FontStyle.Bold;
            valueOut.alignment = TextAnchor.MiddleCenter;
            valueOut.verticalOverflow = VerticalWrapMode.Overflow;
            valueOut.color = new Color(0.95f, 0.97f, 1f, 0.98f);
            valueOut.raycastTarget = false;
            if (string.IsNullOrEmpty(valueOut.text)) valueOut.text = $"{prefix} 100/100";

            var textShadow = labelGo.GetComponent<Shadow>();
            if (textShadow == null) textShadow = labelGo.AddComponent<Shadow>();
            textShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            textShadow.effectDistance = new Vector2(1f, -1f);

            // Asegura que el icono y texto queden arriba del fill
            iconGo.transform.SetAsLastSibling();
            labelGo.transform.SetAsLastSibling();
        }
    }
}
