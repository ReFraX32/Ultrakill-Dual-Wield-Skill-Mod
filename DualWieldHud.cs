using System.Collections.Generic;
using TMPro;
using ULTRAKILL.Cheats;
using UnityEngine;
using UnityEngine.UI;

namespace DualWieldSkill
{
    public enum HudDisplayMode
    {
        StandardBar,
        AltColored,
        AltColorless
    }

    /// <summary>
    /// Native-style HUD element for Dual Wield Skill.
    /// </summary>
    public class DualWieldBarHud : MonoBehaviour
    {
        public static readonly List<DualWieldBarHud> Instances = new List<DualWieldBarHud>();

        public HudDisplayMode displayMode;
        public RectTransform railReferencePanel;
        public RectTransform statsReferencePanel;

        private RectTransform selfRect;
        private Image panelBgImage;
        private Image iconImage;
        private Image barFillImage;
        private Image barBgImage;
        private TextMeshProUGUI valueText;
        private TextMeshProUGUI altText;

        private Sprite hudIconSprite;
        private static Sprite whitePixelSprite;

        private Color currentColor = new Color(1f, 100f / 255f, 0f);
        private Vector3 baseLocalScale = Vector3.one;
        private const float SlimPanelWidth = 16f;
        private const float SlimGap = 2f;

        private Vector2 baseSizeDelta = new Vector2(SlimPanelWidth, 100f);
        private float smoothedFill = 1f;
        private bool initialized;

        // Cached placement values so we only update localPosition when something actually changes
        private float lastScale = -1f;
        private float lastOffsetX = float.NaN;
        private float lastOffsetY = float.NaN;
        private Vector3 lastRailPos;
        private Vector3 lastFillerPos;
        private Vector2 lastFillerSize;

        private static Sprite GetWhitePixelSprite()
        {
            if (whitePixelSprite == null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
                tex.SetPixels(pixels);
                tex.Apply();
                whitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            }
            return whitePixelSprite;
        }

        public void SetupStandardVertical(
            RectTransform railPanel,
            RectTransform fillerPanel,
            Sprite bgSprite,
            Color bgColor,
            Material bgMaterial,
            Sprite iconSprite,
            TMP_FontAsset tmpFont)
        {
            displayMode = HudDisplayMode.StandardBar;
            railReferencePanel = railPanel;
            statsReferencePanel = fillerPanel;
            hudIconSprite = iconSprite;

            selfRect = GetComponent<RectTransform>();
            baseLocalScale = railPanel.localScale;
            baseSizeDelta = new Vector2(SlimPanelWidth, railPanel.rect.height);

            // Match the exact anchors, rotation, scale, and height of the lightning panel,
            // with an ultra-slim width so it hugs the left edge and stays on-screen at high speed
            selfRect.anchorMin = railPanel.anchorMin;
            selfRect.anchorMax = railPanel.anchorMax;
            selfRect.pivot = new Vector2(0.5f, 0.5f);
            selfRect.sizeDelta = baseSizeDelta;
            selfRect.localRotation = railPanel.localRotation;
            selfRect.localScale = baseLocalScale;

            // Background frame child (positive scale so it is never backface-culled by the HUD camera)
            GameObject bgObj = new GameObject("PanelBackground");
            bgObj.transform.SetParent(transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            bgRect.localScale = Vector3.one;
            panelBgImage = bgObj.AddComponent<Image>();
            panelBgImage.sprite = bgSprite;
            panelBgImage.color = bgColor.a > 0.05f ? bgColor : new Color(0.15f, 0.25f, 0.35f, 0.5f);
            panelBgImage.material = bgMaterial;
            panelBgImage.type = (bgSprite != null && bgSprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            panelBgImage.pixelsPerUnitMultiplier = 3f;
            panelBgImage.raycastTarget = false;

            // Crisp vector dual-pistol icon at the top, tinted dynamically by state color
            GameObject iconObj = new GameObject("DualWieldIcon");
            iconObj.transform.SetParent(transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.06f, 0.80f);
            iconRect.anchorMax = new Vector2(0.94f, 0.96f);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
            iconImage = iconObj.AddComponent<Image>();
            iconImage.sprite = hudIconSprite;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            // Slim vertical bar track background (fills bottom -> top)
            GameObject barBgObj = new GameObject("VerticalBarBg");
            barBgObj.transform.SetParent(transform, false);
            RectTransform barBgRect = barBgObj.AddComponent<RectTransform>();
            barBgRect.anchorMin = new Vector2(0.24f, 0.04f);
            barBgRect.anchorMax = new Vector2(0.76f, 0.76f);
            barBgRect.offsetMin = Vector2.zero;
            barBgRect.offsetMax = Vector2.zero;
            barBgImage = barBgObj.AddComponent<Image>();
            barBgImage.sprite = GetWhitePixelSprite();
            barBgImage.color = new Color(0f, 0f, 0f, 0.45f);
            barBgImage.raycastTarget = false;

            // Slim vertical bar fill (bottom -> top)
            GameObject barFillObj = new GameObject("VerticalBarFill");
            barFillObj.transform.SetParent(barBgObj.transform, false);
            RectTransform barFillRect = barFillObj.AddComponent<RectTransform>();
            barFillRect.anchorMin = new Vector2(0.10f, 0.02f);
            barFillRect.anchorMax = new Vector2(0.90f, 0.98f);
            barFillRect.offsetMin = Vector2.zero;
            barFillRect.offsetMax = Vector2.zero;
            barFillImage = barFillObj.AddComponent<Image>();
            barFillImage.sprite = GetWhitePixelSprite();
            barFillImage.type = Image.Type.Filled;
            barFillImage.fillMethod = Image.FillMethod.Vertical;
            barFillImage.fillOrigin = (int)Image.OriginVertical.Bottom;
            barFillImage.fillAmount = 1f;
            barFillImage.raycastTarget = false;

            // Optional value text overlay
            GameObject textObj = new GameObject("DualWieldValueText");
            textObj.transform.SetParent(transform, false);
            valueText = textObj.AddComponent<TextMeshProUGUI>();
            if (tmpFont != null)
            {
                valueText.font = tmpFont;
            }
            valueText.fontSize = 11f;
            valueText.alignment = TextAlignmentOptions.Center;
            Shadow textShadow = textObj.AddComponent<Shadow>();
            textShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            textShadow.effectDistance = new Vector2(1f, -1f);
            valueText.enableWordWrapping = false;
            valueText.raycastTarget = false;
            RectTransform textRect = valueText.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.0f, 0.06f);
            textRect.anchorMax = new Vector2(1.0f, 0.66f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            valueText.gameObject.SetActive(DualWieldConfig.NewHudShowText != null && DualWieldConfig.NewHudShowText.value);

            if (DualWieldMod.Instance != null)
            {
                smoothedFill = DualWieldMod.Instance.GetChargeFillAmount();
                currentColor = DualWieldMod.Instance.GetStateColor();
            }

            SetLayerRecursively(gameObject, railPanel.gameObject.layer);

            initialized = true;
            RefreshVisibility();
            UpdatePlacementIfNeeded(true);
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        public void SetupAlt(HudDisplayMode mode)
        {
            displayMode = mode;
            selfRect = GetComponent<RectTransform>();
            altText = transform.Find("Text (TMP)")?.GetComponent<TextMeshProUGUI>();
            if (altText != null && displayMode == HudDisplayMode.AltColored)
            {
                altText.fontMaterial = altText.fontSharedMaterial;
                altText.SetMaterialDirty();
            }

            if (DualWieldMod.Instance != null)
            {
                currentColor = DualWieldMod.Instance.GetStateColor();
            }

            initialized = true;
            RefreshVisibility();
        }

        private void Awake()
        {
            if (!Instances.Contains(this))
                Instances.Add(this);
        }

        private void OnDestroy()
        {
            Instances.Remove(this);
        }

        public static void DestroyAll()
        {
            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                if (Instances[i] != null)
                {
                    Destroy(Instances[i].gameObject);
                }
            }
            Instances.Clear();
        }

        public static void RefreshAllVisibility()
        {
            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                if (Instances[i] == null)
                {
                    Instances.RemoveAt(i);
                    continue;
                }
                Instances[i].RefreshVisibility();
            }
        }

        public void RefreshVisibility()
        {
            if (DualWieldMod.Instance == null || DualWieldConfig.HudStyleSetting == null)
            {
                gameObject.SetActive(false);
                return;
            }

            bool isNewStyle = DualWieldConfig.HudStyleSetting.value == HudStyle.New;
            bool isMenu = DualWieldMod.IsRealMenu();
            bool isDead = NewMovement.Instance != null && NewMovement.Instance.dead;
            bool hideUi = HideUI.Active;

            if (!isNewStyle || isMenu || isDead || hideUi)
            {
                gameObject.SetActive(false);
                return;
            }

            HudController hc = HudController.Instance;
            if (hc == null)
            {
                gameObject.SetActive(displayMode == HudDisplayMode.StandardBar);
                return;
            }

            bool show = false;
            if (displayMode == HudDisplayMode.StandardBar)
                show = !hc.altHud && !hc.colorless;
            else if (displayMode == HudDisplayMode.AltColored)
                show = hc.altHud && !hc.colorless;
            else if (displayMode == HudDisplayMode.AltColorless)
                show = hc.colorless;

            gameObject.SetActive(show);
        }

        private void Update()
        {
            if (!initialized || DualWieldMod.Instance == null)
                return;

            RefreshVisibility();
            if (!gameObject.activeSelf)
                return;

            float targetFill = Mathf.Clamp01(DualWieldMod.Instance.GetChargeFillAmount());
            Color targetColor = DualWieldMod.Instance.GetStateColor();
            float lerpFactor = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);

            smoothedFill = Mathf.Lerp(smoothedFill, targetFill, lerpFactor);
            currentColor = Color.Lerp(currentColor, targetColor, lerpFactor);

            if (displayMode == HudDisplayMode.StandardBar)
            {
                UpdateStandardVerticalBar();
            }
            else
            {
                UpdateAltReadout();
            }
        }

        private void UpdateStandardVerticalBar()
        {
            bool readyOrActive = DualWieldMod.Instance.CanActivate() || DualWieldMod.Instance.IsSkillActive;

            if (barFillImage != null)
            {
                barFillImage.fillAmount = smoothedFill;
                barFillImage.color = currentColor;
            }

            if (iconImage != null)
            {
                if (hudIconSprite != null && iconImage.sprite != hudIconSprite)
                    iconImage.sprite = hudIconSprite;
                iconImage.color = readyOrActive ? currentColor : new Color(currentColor.r, currentColor.g, currentColor.b, 0.65f);
            }

            // Sync background panel alpha with Railcannon panel background opacity setting
            if (panelBgImage != null && railReferencePanel != null)
            {
                Image refBg = railReferencePanel.GetComponent<Image>();
                if (refBg != null && refBg.color.a > 0.05f)
                {
                    panelBgImage.color = refBg.color;
                }
            }

            if (valueText != null)
            {
                bool showText = DualWieldConfig.NewHudShowText.value;
                int stackCount = DualWieldMod.Instance.ActiveStackCount;
                bool showStackBadge = !showText && DualWieldMod.Instance.IsSkillActive && stackCount > 1;
                bool active = showText || showStackBadge;

                if (valueText.gameObject.activeSelf != active)
                    valueText.gameObject.SetActive(active);

                if (active)
                {
                    valueText.text = showText
                        ? DualWieldMod.Instance.GetCompactStatusText()
                        : $"x{stackCount}";
                    valueText.color = Color.white;
                }
            }

            UpdatePlacementIfNeeded(false);
        }

        private void UpdatePlacementIfNeeded(bool force)
        {
            if (selfRect == null || railReferencePanel == null || statsReferencePanel == null)
                return;

            float hudScale = DualWieldConfig.NewHudScale.value;
            float offsetX = DualWieldConfig.NewHudOffsetX.value;
            float offsetY = DualWieldConfig.NewHudOffsetY.value;

            Vector3 railPos = railReferencePanel.localPosition;
            Vector3 fillerPos = statsReferencePanel.localPosition;
            Vector2 fillerSize = statsReferencePanel.rect.size;

            if (!force &&
                Mathf.Approximately(hudScale, lastScale) &&
                Mathf.Approximately(offsetX, lastOffsetX) &&
                Mathf.Approximately(offsetY, lastOffsetY) &&
                railPos == lastRailPos &&
                fillerPos == lastFillerPos &&
                fillerSize == lastFillerSize)
            {
                return;
            }

            lastScale = hudScale;
            lastOffsetX = offsetX;
            lastOffsetY = offsetY;
            lastRailPos = railPos;
            lastFillerPos = fillerPos;
            lastFillerSize = fillerSize;

            selfRect.localScale = baseLocalScale * hudScale;

            // Pure sibling local-space math (no GetWorldCorners / no += delta feedback loop / zero camera sway flicker)
            float railScaleX = Mathf.Abs(railReferencePanel.localScale.x);
            float railScaleY = Mathf.Abs(railReferencePanel.localScale.y);
            float fillerScaleX = Mathf.Abs(statsReferencePanel.localScale.x);

            float railCenterY = railPos.y + railReferencePanel.rect.center.y * railScaleY;
            float fillerLeft = fillerPos.x + statsReferencePanel.rect.xMin * fillerScaleX;

            float selfWidth = SlimPanelWidth * railScaleX * hudScale;
            float targetX = fillerLeft - SlimGap - (selfWidth * 0.5f) + offsetX;
            float targetY = railCenterY + offsetY;

            selfRect.localPosition = new Vector3(targetX, targetY, railPos.z);
        }

        private void UpdateAltReadout()
        {
            if (altText == null)
                return;

            altText.text = DualWieldMod.Instance.GetCompactStatusText();
            if (displayMode == HudDisplayMode.AltColored)
            {
                altText.color = currentColor;
            }
        }
    }
}
