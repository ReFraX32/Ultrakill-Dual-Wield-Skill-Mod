using BepInEx;
using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using ULTRAKILL.Cheats;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DualWieldSkill
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.eternalUnion.pluginConfigurator")]
    public class DualWieldMod : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ReFraX.ultrakill.dualwieldskill";
        public const string PluginName = "Dual Wield Skill";
        public const string PluginVersion = "2.2.0";

        public static DualWieldMod Instance;

        // Sprites
        private Sprite activeSprite;
        private Sprite inactiveSprite;
        private Sprite newHudIconSprite;

        // Legacy UI
        private Canvas legacyCanvas;
        private CanvasGroup legacyCanvasGroup;
        private GameObject legacyContainer;
        private Image legacyActiveIcon;
        private Image legacyInactiveIcon;
        private Text legacyTimerText;
        private Font customFont;
        private float lastLegacyX;
        private float lastLegacyY;
        private float lastLegacyScale = 1.0f;

        // New UI loader coroutine
        private Coroutine newHudCoroutine;

        // Scene / UI state
        private float sceneLoadTime;
        private bool uiFadeInStarted;
        private bool inputEnabled = true;
        private bool wasDead;

        // Skill state
        private static readonly FieldInfo DualWieldJuiceGivenField = AccessTools.Field(typeof(DualWield), "juiceGiven");
        private const float HoldToStackThreshold = 0.35f;

        private bool isSkillActive;
        private readonly List<DualWield> activeModDualWields = new List<DualWield>();
        private bool sameKeyHoldActive;
        private float sameKeyHoldTime;
        private bool sameKeyTriggeredStack;

        // Timed mechanic state
        private float activeTimeRemaining;
        private float cooldownRemaining;
        private float cooldownTotal;

        // Reserve mechanic state
        private float reserveTimeLeft = 30f;

        // Kills mechanic state
        private int currentKills;

        // Blood mechanic state
        private float currentBlood;

        private void Awake()
        {
            Instance = this;

            activeSprite = LoadEmbeddedResource("Dual_Wield_Skill.Assets.Dual Wield Skill Icon.png");
            inactiveSprite = LoadEmbeddedResource("Dual_Wield_Skill.Assets.Dual Wield Skill Icon Inactive.png");
            newHudIconSprite = LoadEmbeddedResource("Dual_Wield_Skill.Assets.Dual Wield Skill Icon New.png");
            customFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            DualWieldConfig.Initialize(
                activeSprite,
                OnMechanicChanged,
                OnInfiniteDurationChanged,
                OnTimedCooldownChanged,
                OnHudStyleChanged,
                OnMechanicSettingsChanged
            );

            reserveTimeLeft = DualWieldConfig.ReserveMaxDuration.value;

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();

            CheckBepInExConfig();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            CreateLegacyUI();
            if (!IsRealMenu())
            {
                StartNewHudCreation();
            }
        }

        private void CheckBepInExConfig()
        {
            string configPath = Path.Combine(Paths.ConfigPath, "BepInEx.cfg");
            if (File.Exists(configPath) && File.ReadAllText(configPath).Contains("HideManagerGameObject = false"))
            {
                Logger.LogWarning("For the Dual Wield Skill mod to function correctly with newer ULTRAKILL versions, please set 'HideManagerGameObject = true' in BepInEx.cfg.");
            }
        }

        private void OnMechanicChanged(SkillMechanic newMechanic)
        {
            ResetSkill(true);
        }

        private void OnInfiniteDurationChanged(bool isInfinite)
        {
            float maxReserve = Mathf.Max(1f, DualWieldConfig.ReserveMaxDuration.value);
            float duration = Mathf.Max(1f, DualWieldConfig.PowerUpDuration.value);

            if (isInfinite)
            {
                cooldownRemaining = 0f;
                reserveTimeLeft = maxReserve;
                if (isSkillActive)
                {
                    activeTimeRemaining = duration;
                    SyncPowerUpMeter(duration, duration);
                }
            }
            else
            {
                if (isSkillActive)
                {
                    activeTimeRemaining = duration;
                    reserveTimeLeft = maxReserve;
                    float syncDuration = DualWieldConfig.Mechanic.value == SkillMechanic.Reserve ? maxReserve : duration;
                    SyncPowerUpMeter(syncDuration, syncDuration);
                }
            }

            DualWieldBarHud.RefreshAllVisibility();
        }

        private void OnTimedCooldownChanged(float oldCooldown, float newCooldown)
        {
            if (DualWieldConfig.Mechanic.value != SkillMechanic.Timed)
                return;

            if (cooldownRemaining > 0f && oldCooldown > 0f)
            {
                float ratio = Mathf.Clamp01(cooldownRemaining / oldCooldown);
                cooldownRemaining = ratio * newCooldown;
                cooldownTotal = newCooldown;
            }
        }

        private void OnMechanicSettingsChanged()
        {
            float maxReserve = DualWieldConfig.ReserveMaxDuration.value;
            if (reserveTimeLeft > maxReserve)
                reserveTimeLeft = maxReserve;

            int killsReq = DualWieldConfig.KillsRequired.value;
            if (currentKills > killsReq)
                currentKills = killsReq;

            float bloodReq = DualWieldConfig.BloodRequired.value;
            if (currentBlood > bloodReq)
                currentBlood = bloodReq;
        }

        private void OnHudStyleChanged(HudStyle newStyle)
        {
            if (newStyle == HudStyle.New)
            {
                SetLegacyUIVisibility(false);
                if (!IsRealMenu() && DualWieldBarHud.Instances.Count == 0)
                {
                    StartNewHudCreation();
                }
                else
                {
                    DualWieldBarHud.RefreshAllVisibility();
                }
            }
            else
            {
                DualWieldBarHud.RefreshAllVisibility();
                if (!IsRealMenu() && !(NewMovement.Instance != null && NewMovement.Instance.dead) && !HideUI.Active)
                {
                    SetLegacyUIVisibility(true);
                    if (legacyCanvasGroup != null)
                        legacyCanvasGroup.alpha = 1f;
                }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResetSkill(false);
            DualWieldBarHud.DestroyAll();

            sceneLoadTime = Time.time;
            uiFadeInStarted = false;

            if (legacyCanvasGroup != null)
            {
                legacyCanvasGroup.alpha = 0f;
            }

            UpdateLegacyUIPosition();
            Invoke(nameof(EnsureLegacyUIVisible), 3.0f);

            if (!IsRealMenu())
            {
                StartNewHudCreation();
            }
        }

        private void EnsureLegacyUIVisible()
        {
            if (DualWieldConfig.HudStyleSetting.value != HudStyle.Legacy)
                return;

            if (!uiFadeInStarted && !IsRealMenu() && !IsPauseMenu() && !HideUI.Active)
            {
                uiFadeInStarted = true;
                SetLegacyUIVisibility(true);
                if (legacyCanvasGroup != null)
                    legacyCanvasGroup.alpha = 1f;
            }
        }

        private void StartNewHudCreation()
        {
            if (newHudCoroutine != null)
            {
                StopCoroutine(newHudCoroutine);
            }
            newHudCoroutine = StartCoroutine(CreateNewHudCoroutine());
        }

        private IEnumerator CreateNewHudCoroutine()
        {
            float elapsed = 0f;
            RailcannonMeter railMeter = null;
            Image railSelfImage = null;

            while (railSelfImage == null)
            {
                if (IsRealMenu())
                {
                    newHudCoroutine = null;
                    yield break;
                }

                if (NewMovement.Instance != null)
                {
                    Transform hudRoot = NewMovement.Instance.transform.Find("Main Camera/HUD Camera/HUD/GunCanvas");
                    if (hudRoot != null)
                    {
                        railMeter = hudRoot.GetComponentInChildren<RailcannonMeter>(true);
                        if (railMeter != null)
                        {
                            railSelfImage = railMeter.GetComponent<Image>();
                        }
                    }
                }

                if (railSelfImage != null)
                    break;

                elapsed += Time.unscaledDeltaTime;
                if (elapsed > 8f)
                {
                    Logger.LogWarning("Could not find RailcannonMeter vertical panel to create the Dual Wield HUD.");
                    newHudCoroutine = null;
                    yield break;
                }

                yield return null;
            }

            DualWieldBarHud.DestroyAll();

            TMP_FontAsset sharedFont = null;
            GameObject canvasRoot = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Canvas");
            Transform altSpeedo = canvasRoot?.transform.Find("Crosshair Filler/AltHud/Filler/Speedometer");
            Transform altSpeedoColorless = canvasRoot?.transform.Find("Crosshair Filler/AltHud (2)/Filler/Speedometer");

            if (altSpeedo != null)
            {
                sharedFont = altSpeedo.Find("Text (TMP)")?.GetComponent<TextMeshProUGUI>()?.font;
            }

            RectTransform railRect = railSelfImage.GetComponent<RectTransform>();
            Transform hudParent = railRect.parent;

            // Find the Filler panel (sibling of RailcannonPanel inside StatsPanel)
            RectTransform fillerPanel = null;
            if (hudParent != null)
            {
                Transform fillerTf = hudParent.Find("Filler");
                if (fillerTf != null)
                    fillerPanel = fillerTf.GetComponent<RectTransform>();
            }
            if (fillerPanel == null && NewMovement.Instance != null)
            {
                fillerPanel = NewMovement.Instance.transform.Find("Main Camera/HUD Camera/HUD/GunCanvas/StatsPanel/Filler")?.GetComponent<RectTransform>();
            }

            // Create clean vertical panel parented beside the lightning panel (on the LEFT of the weapon HUD)
            GameObject barObj = new GameObject("DualWieldSkillBar", typeof(RectTransform));
            barObj.transform.SetParent(hudParent, false);
            barObj.layer = railRect.gameObject.layer;

            DualWieldBarHud barHud = barObj.AddComponent<DualWieldBarHud>();
            barHud.SetupStandardVertical(
                railRect,
                fillerPanel,
                railSelfImage.sprite,
                railSelfImage.color,
                railSelfImage.material,
                newHudIconSprite != null ? newHudIconSprite : activeSprite,
                sharedFont
            );

            // Alt HUD (colored)
            if (altSpeedo != null)
            {
                GameObject altObj = Instantiate(altSpeedo.gameObject, altSpeedo.parent);
                altObj.name = "DualWieldSkillAlt";
                Speedometer sp = altObj.GetComponent<Speedometer>();
                if (sp != null) Destroy(sp);

                TextMeshProUGUI titleTmp = altObj.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
                if (titleTmp != null) titleTmp.text = "DUAL";

                altObj.transform.localPosition = new Vector3(-360f, -360f, 0f);

                DualWieldBarHud altHud = altObj.AddComponent<DualWieldBarHud>();
                altHud.SetupAlt(HudDisplayMode.AltColored);
            }

            // Alt HUD (colorless)
            if (altSpeedoColorless != null)
            {
                GameObject altObj2 = Instantiate(altSpeedoColorless.gameObject, altSpeedoColorless.parent);
                altObj2.name = "DualWieldSkillAltColorless";
                Speedometer sp2 = altObj2.GetComponent<Speedometer>();
                if (sp2 != null) Destroy(sp2);

                TextMeshProUGUI titleTmp2 = altObj2.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
                if (titleTmp2 != null) titleTmp2.text = "DUAL";

                altObj2.transform.localPosition = new Vector3(-360f, -360f, 0f);

                DualWieldBarHud altHud2 = altObj2.AddComponent<DualWieldBarHud>();
                altHud2.SetupAlt(HudDisplayMode.AltColorless);
            }

            DualWieldBarHud.RefreshAllVisibility();
            newHudCoroutine = null;
        }

        public bool IsSkillActive => isSkillActive;
        public int ActiveStackCount => activeModDualWields.Count;

        private void CreateLegacyUI()
        {
            GameObject existingCanvas = GameObject.Find("DualWieldCanvas");
            if (existingCanvas != null)
            {
                Destroy(existingCanvas);
            }

            GameObject canvasObj = new GameObject("DualWieldCanvas");
            legacyCanvas = canvasObj.AddComponent<Canvas>();
            legacyCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            legacyCanvasGroup = canvasObj.AddComponent<CanvasGroup>();
            legacyCanvasGroup.alpha = 0f;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            DontDestroyOnLoad(canvasObj);

            GameObject cooldownObject = new GameObject("CooldownUI");
            cooldownObject.transform.SetParent(legacyCanvas.transform, false);

            try
            {
                legacyContainer = new GameObject("UIContainer");
                legacyContainer.transform.SetParent(cooldownObject.transform, false);

                RectTransform containerRect = legacyContainer.AddComponent<RectTransform>();
                containerRect.anchorMin = new Vector2(0.5f, 0.5f);
                containerRect.anchorMax = new Vector2(0.5f, 0.5f);
                containerRect.pivot = new Vector2(0.5f, 0.5f);
                containerRect.sizeDelta = new Vector2(150, 150);

                GameObject inactiveIconObj = new GameObject("InactiveIcon");
                inactiveIconObj.transform.SetParent(legacyContainer.transform, false);
                legacyInactiveIcon = inactiveIconObj.AddComponent<Image>();
                legacyInactiveIcon.sprite = inactiveSprite;
                legacyInactiveIcon.type = Image.Type.Simple;
                legacyInactiveIcon.preserveAspect = true;

                GameObject activeIconObj = new GameObject("ActiveIcon");
                activeIconObj.transform.SetParent(legacyContainer.transform, false);
                legacyActiveIcon = activeIconObj.AddComponent<Image>();
                legacyActiveIcon.sprite = activeSprite;
                legacyActiveIcon.type = Image.Type.Filled;
                legacyActiveIcon.fillMethod = Image.FillMethod.Radial360;
                legacyActiveIcon.fillOrigin = 2;
                legacyActiveIcon.fillClockwise = true;
                legacyActiveIcon.preserveAspect = true;

                foreach (RectTransform rect in new[] { legacyInactiveIcon.GetComponent<RectTransform>(), legacyActiveIcon.GetComponent<RectTransform>() })
                {
                    rect.anchorMin = new Vector2(0.5f, 0.5f);
                    rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new Vector2(100, 100);
                }

                GameObject timerObject = new GameObject("TimerText");
                timerObject.transform.SetParent(legacyContainer.transform, false);
                legacyTimerText = timerObject.AddComponent<Text>();
                legacyTimerText.font = customFont;
                legacyTimerText.fontSize = 24;
                legacyTimerText.color = Color.yellow;
                legacyTimerText.alignment = TextAnchor.MiddleCenter;

                RectTransform timerRect = legacyTimerText.GetComponent<RectTransform>();
                timerRect.anchorMin = new Vector2(0.5f, 0.5f);
                timerRect.anchorMax = new Vector2(0.5f, 0.5f);
                timerRect.pivot = new Vector2(0.5f, 0.5f);
                timerRect.anchoredPosition = Vector2.zero;
                timerRect.sizeDelta = new Vector2(150, 50);

                timerRect.SetAsLastSibling();

                UpdateLegacyUIPosition();
            }
            catch (System.Exception e)
            {
                Logger.LogError("Error setting up legacy UI: " + e);
            }
        }

        private void UpdateLegacyUIPosition()
        {
            if (legacyContainer == null || legacyCanvas == null)
                return;

            RectTransform containerRect = legacyContainer.GetComponent<RectTransform>();
            if (containerRect == null)
                return;

            float xPos = DualWieldConfig.LegacyXPosition.value;
            float yPos = DualWieldConfig.LegacyYPosition.value;
            float scale = DualWieldConfig.LegacyScale.value;

            containerRect.anchoredPosition = new Vector2(xPos, yPos);
            containerRect.localScale = new Vector3(scale, scale, 1f);

            lastLegacyX = xPos;
            lastLegacyY = yPos;
            lastLegacyScale = scale;
        }

        private Sprite LoadEmbeddedResource(string resourceName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    Logger.LogError($"Resource not found: {resourceName}");
                    return null;
                }

                byte[] buffer = new byte[stream.Length];
                stream.Read(buffer, 0, buffer.Length);

                Texture2D texture = new Texture2D(2, 2);
                ImageConversion.LoadImage(texture, buffer);

                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }

        private static bool IsInfiniteDurationActive()
        {
            return (DualWieldConfig.InfiniteDuration != null && DualWieldConfig.InfiniteDuration.value)
                || NoWeaponCooldown.NoCooldown
                || InfinitePowerUps.Enabled;
        }

        private void Update()
        {
            if (IsRealMenu())
            {
                SetLegacyUIVisibility(false);
                inputEnabled = false;
                return;
            }

            bool isDead = NewMovement.Instance != null && NewMovement.Instance.dead;
            if (isDead)
            {
                ResetHoldState();
                SetLegacyUIVisibility(false);
                DualWieldBarHud.RefreshAllVisibility();
                if (isSkillActive)
                    EndModDualWields(false);
                wasDead = true;
                inputEnabled = false;
                return;
            }
            else if (wasDead)
            {
                wasDead = false;
                UpdateLegacyUIPosition();
                DualWieldBarHud.RefreshAllVisibility();
            }

            bool paused = IsPauseMenu();
            inputEnabled = !paused;

            // Update skill timers & state while not paused
            if (!paused)
            {
                UpdateSkillState();
                HandleInput();
            }
            else
            {
                ResetHoldState();
            }

            // Update legacy UI visibility and display
            UpdateLegacyUI();
        }

        private void ResetHoldState()
        {
            sameKeyHoldActive = false;
            sameKeyHoldTime = 0f;
            sameKeyTriggeredStack = false;
        }

        private float GetUsageMultiplier()
        {
            if (!isSkillActive || DualWieldConfig.StackScalesUsage == null || !DualWieldConfig.StackScalesUsage.value)
                return 1f;

            return Mathf.Max(1, activeModDualWields.Count);
        }

        private void UpdateSkillState()
        {
            // Prune externally destroyed DualWield instances
            activeModDualWields.RemoveAll(dw => dw == null);
            if (isSkillActive && activeModDualWields.Count == 0)
            {
                isSkillActive = false;
                activeTimeRemaining = 0f;
                ResetHoldState();
            }

            SkillMechanic mechanic = DualWieldConfig.Mechanic.value;
            bool infinite = IsInfiniteDurationActive();

            switch (mechanic)
            {
                case SkillMechanic.Reserve:
                    UpdateReserveMechanic(infinite);
                    break;

                case SkillMechanic.Timed:
                    UpdateTimedMechanic(infinite);
                    break;

                case SkillMechanic.Kills:
                case SkillMechanic.Blood:
                    UpdateChargeBasedMechanic(infinite);
                    break;
            }
        }

        private void UpdateReserveMechanic(bool infinite)
        {
            float maxReserve = Mathf.Max(1f, DualWieldConfig.ReserveMaxDuration.value);

            if (infinite)
            {
                reserveTimeLeft = maxReserve;
                if (isSkillActive)
                {
                    SyncPowerUpMeter(reserveTimeLeft, maxReserve);
                }
                return;
            }

            if (isSkillActive)
            {
                reserveTimeLeft -= Time.deltaTime * GetUsageMultiplier();
                if (reserveTimeLeft <= 0f)
                {
                    reserveTimeLeft = 0f;
                    EndModDualWields(true);
                }
                else
                {
                    SyncPowerUpMeter(reserveTimeLeft, maxReserve);
                }
            }
            else
            {
                reserveTimeLeft = Mathf.Min(maxReserve, reserveTimeLeft + Time.deltaTime * DualWieldConfig.ReserveRefillRate.value);
            }
        }

        private void UpdateTimedMechanic(bool infinite)
        {
            if (isSkillActive)
            {
                if (!infinite)
                {
                    float maxDuration = Mathf.Max(1f, DualWieldConfig.PowerUpDuration.value);
                    activeTimeRemaining -= Time.deltaTime * GetUsageMultiplier();
                    if (activeTimeRemaining <= 0f)
                    {
                        activeTimeRemaining = 0f;
                        EndModDualWields(true);
                    }
                    else if (DualWieldConfig.StackScalesUsage.value && activeModDualWields.Count > 1)
                    {
                        SyncPowerUpMeter(activeTimeRemaining, maxDuration);
                    }
                }
                else
                {
                    activeTimeRemaining = DualWieldConfig.PowerUpDuration.value;
                    SyncPowerUpMeter(activeTimeRemaining, activeTimeRemaining);
                }
            }

            if (cooldownRemaining > 0f)
            {
                if (infinite)
                {
                    cooldownRemaining = 0f;
                }
                else
                {
                    cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
                }
            }
        }

        private void UpdateChargeBasedMechanic(bool infinite)
        {
            if (isSkillActive)
            {
                if (!infinite)
                {
                    float maxDuration = Mathf.Max(1f, DualWieldConfig.PowerUpDuration.value);
                    activeTimeRemaining -= Time.deltaTime * GetUsageMultiplier();
                    if (activeTimeRemaining <= 0f)
                    {
                        activeTimeRemaining = 0f;
                        EndModDualWields(true);
                    }
                    else if (DualWieldConfig.StackScalesUsage.value && activeModDualWields.Count > 1)
                    {
                        SyncPowerUpMeter(activeTimeRemaining, maxDuration);
                    }
                }
                else
                {
                    activeTimeRemaining = DualWieldConfig.PowerUpDuration.value;
                    SyncPowerUpMeter(activeTimeRemaining, activeTimeRemaining);
                }
            }
        }

        private bool HasExternalDualWield()
        {
            if (MonoSingleton<GunControl>.Instance == null)
                return false;

            DualWield[] all = MonoSingleton<GunControl>.Instance.GetComponentsInChildren<DualWield>();
            return all != null && all.Length > activeModDualWields.Count;
        }

        private void SyncPowerUpMeter(float currentJuice, float maxJuice)
        {
            if (HasExternalDualWield())
                return;

            PowerUpMeter meter = MonoSingleton<PowerUpMeter>.Instance;
            if (meter == null)
                return;

            meter.latestMaxJuice = Mathf.Max(maxJuice, 0.1f);
            meter.juice = Mathf.Max(currentJuice, 0.05f);
        }

        private void HandleInput()
        {
            if (!inputEnabled)
            {
                ResetHoldState();
                return;
            }

            if (Time.time - sceneLoadTime < 2.5f)
            {
                ResetHoldState();
                return;
            }

            if (MonoSingleton<FistControl>.Instance != null && MonoSingleton<FistControl>.Instance.shopping)
            {
                ResetHoldState();
                return;
            }

            KeyCode activateKey = DualWieldConfig.ActivateKey.value;
            KeyCode cancelKey = DualWieldConfig.CancelKey.value;
            bool allowStacking = DualWieldConfig.AllowStacking != null && DualWieldConfig.AllowStacking.value;

            if (isSkillActive)
            {
                bool sameKey = activateKey != KeyCode.None && activateKey == cancelKey;

                if (sameKey && allowStacking)
                {
                    if (Input.GetKeyDown(activateKey))
                    {
                        sameKeyHoldActive = true;
                        sameKeyHoldTime = 0f;
                        sameKeyTriggeredStack = false;
                    }

                    if (sameKeyHoldActive)
                    {
                        if (Input.GetKey(activateKey))
                        {
                            sameKeyHoldTime += Time.unscaledDeltaTime;
                            if (!sameKeyTriggeredStack && sameKeyHoldTime >= HoldToStackThreshold)
                            {
                                sameKeyTriggeredStack = true;
                                TryStackSkill();
                            }
                        }
                        else
                        {
                            bool shouldCancel = !sameKeyTriggeredStack;
                            ResetHoldState();
                            if (shouldCancel)
                            {
                                EndModDualWields(true);
                            }
                        }
                    }
                }
                else
                {
                    ResetHoldState();
                    if (cancelKey != KeyCode.None && Input.GetKeyDown(cancelKey))
                    {
                        EndModDualWields(true);
                    }
                    else if (allowStacking && activateKey != KeyCode.None && Input.GetKeyDown(activateKey))
                    {
                        TryStackSkill();
                    }
                }
            }
            else
            {
                ResetHoldState();
                if (activateKey != KeyCode.None && Input.GetKeyDown(activateKey) && CanActivate())
                {
                    ActivateSkill();
                }
            }
        }

        private void TryStackSkill()
        {
            if (!isSkillActive || !DualWieldConfig.AllowStacking.value)
                return;

            activeModDualWields.RemoveAll(dw => dw == null);
            int maxStacks = Mathf.Max(2, DualWieldConfig.MaxStacks.value);
            if (activeModDualWields.Count >= maxStacks)
                return;

            bool infinite = IsInfiniteDurationActive();
            SkillMechanic mechanic = DualWieldConfig.Mechanic.value;

            float remaining;
            if (infinite)
            {
                remaining = Mathf.Max(30f, DualWieldConfig.PowerUpDuration.value);
            }
            else if (mechanic == SkillMechanic.Reserve)
            {
                if (reserveTimeLeft <= 0.05f)
                    return;
                remaining = reserveTimeLeft;
            }
            else
            {
                if (activeTimeRemaining <= 0.05f)
                    return;
                remaining = activeTimeRemaining;
            }

            // Pass slightly less than current meter juice so DualWield.Start() does not spike PowerUpMeter.latestMaxJuice
            float spawnJuice = Mathf.Max(0.05f, remaining - 0.1f);
            DualWield spawned = SpawnDualWield(spawnJuice);
            if (spawned != null)
            {
                activeModDualWields.Add(spawned);
            }
        }

        public bool CanActivate()
        {
            if (isSkillActive)
                return false;

            if (IsInfiniteDurationActive())
                return true;

            switch (DualWieldConfig.Mechanic.value)
            {
                case SkillMechanic.Reserve:
                    float threshold = Mathf.Min(DualWieldConfig.ReserveMinThreshold.value, DualWieldConfig.ReserveMaxDuration.value);
                    return reserveTimeLeft >= threshold;

                case SkillMechanic.Timed:
                    return cooldownRemaining <= 0f;

                case SkillMechanic.Kills:
                    return currentKills >= DualWieldConfig.KillsRequired.value;

                case SkillMechanic.Blood:
                    return currentBlood >= DualWieldConfig.BloodRequired.value;

                default:
                    return false;
            }
        }

        private void ActivateSkill()
        {
            float duration;
            SkillMechanic mechanic = DualWieldConfig.Mechanic.value;
            bool infinite = IsInfiniteDurationActive();

            if (infinite)
            {
                duration = Mathf.Max(30f, DualWieldConfig.PowerUpDuration.value);
                activeTimeRemaining = duration;
            }
            else
            {
                switch (mechanic)
                {
                    case SkillMechanic.Reserve:
                        duration = Mathf.Max(0.1f, reserveTimeLeft);
                        break;

                    case SkillMechanic.Timed:
                        duration = DualWieldConfig.PowerUpDuration.value;
                        cooldownTotal = DualWieldConfig.CooldownTime.value;
                        cooldownRemaining = cooldownTotal;
                        activeTimeRemaining = duration;
                        break;

                    case SkillMechanic.Kills:
                        duration = DualWieldConfig.PowerUpDuration.value;
                        currentKills = 0;
                        activeTimeRemaining = duration;
                        break;

                    case SkillMechanic.Blood:
                        duration = DualWieldConfig.PowerUpDuration.value;
                        currentBlood = 0f;
                        activeTimeRemaining = duration;
                        break;

                    default:
                        return;
                }
            }

            DualWield spawned = SpawnDualWield(duration);
            if (spawned != null)
            {
                activeModDualWields.Add(spawned);
                isSkillActive = true;

                if (infinite)
                {
                    SyncPowerUpMeter(duration, duration);
                }
                else if (mechanic == SkillMechanic.Reserve)
                {
                    SyncPowerUpMeter(reserveTimeLeft, DualWieldConfig.ReserveMaxDuration.value);
                }
            }
        }

        private DualWield SpawnDualWield(float duration)
        {
            if (!MonoSingleton<GunControl>.Instance)
                return null;

            GameObject obj = new GameObject("DualWieldSkillInstance");
            obj.transform.SetParent(MonoSingleton<GunControl>.Instance.transform, true);
            obj.transform.localRotation = Quaternion.identity;

            DualWield[] existing = MonoSingleton<GunControl>.Instance.GetComponentsInChildren<DualWield>();
            if (existing != null && existing.Length % 2 == 0)
            {
                obj.transform.localScale = new Vector3(-1f, 1f, 1f);
            }
            else
            {
                obj.transform.localScale = Vector3.one;
            }

            if (existing == null || existing.Length == 0)
            {
                obj.transform.localPosition = Vector3.zero;
            }
            else if (existing.Length % 2 == 0)
            {
                obj.transform.localPosition = new Vector3((existing.Length / 2) * -1.5f, 0f, 0f);
            }
            else
            {
                obj.transform.localPosition = new Vector3(((existing.Length + 1) / 2) * 1.5f, 0f, 0f);
            }

            DualWield dualWield = obj.AddComponent<DualWield>();
            dualWield.delay = 0.05f;
            dualWield.juiceAmount = duration;

            if (existing != null && existing.Length != 0)
            {
                dualWield.delay += existing.Length / 20f;
            }

            return dualWield;
        }

        public void EndModDualWields(bool endPowerUpMeterIfNoOthers)
        {
            ResetHoldState();
            HashSet<DualWield> endedSet = new HashSet<DualWield>();
            for (int i = activeModDualWields.Count - 1; i >= 0; i--)
            {
                DualWield dw = activeModDualWields[i];
                if (dw != null)
                {
                    endedSet.Add(dw);
                    // Guard against cancelling before DualWield.Start() runs, which would decrement vanilla counters prematurely
                    bool juiceGiven = DualWieldJuiceGivenField != null && (bool)DualWieldJuiceGivenField.GetValue(dw);
                    if (juiceGiven)
                    {
                        dw.EndPowerUp();
                    }
                    else
                    {
                        Destroy(dw.gameObject);
                    }
                }
            }
            activeModDualWields.Clear();
            isSkillActive = false;
            activeTimeRemaining = 0f;

            // Refresh weapon position once all dual-wield counters have been decremented
            if (MonoSingleton<GunControl>.Instance != null && MonoSingleton<GunControl>.Instance.currentWeapon != null)
            {
                WeaponPos wp = MonoSingleton<GunControl>.Instance.currentWeapon.GetComponentInChildren<WeaponPos>();
                if (wp != null)
                    wp.CheckPosition();
            }

            if (endPowerUpMeterIfNoOthers && MonoSingleton<PowerUpMeter>.Instance != null)
            {
                bool hasExternalDualWield = false;
                if (MonoSingleton<GunControl>.Instance != null)
                {
                    DualWield[] all = MonoSingleton<GunControl>.Instance.GetComponentsInChildren<DualWield>();
                    hasExternalDualWield = all != null && all.Any(d => d != null && !endedSet.Contains(d));
                }

                if (!hasExternalDualWield && MonoSingleton<PowerUpMeter>.Instance.juice > 0f)
                {
                    MonoSingleton<PowerUpMeter>.Instance.EndPowerUp();
                }
            }
        }

        public void OnEnemyKilled()
        {
            if (DualWieldConfig.Mechanic.value != SkillMechanic.Kills)
                return;

            if (IsRealMenu() || (NewMovement.Instance != null && NewMovement.Instance.dead))
                return;

            if (isSkillActive && !DualWieldConfig.ChargeWhileActive.value)
                return;

            int required = DualWieldConfig.KillsRequired.value;
            if (currentKills < required)
            {
                currentKills++;
            }
        }

        public void OnBloodRegained(int amount)
        {
            if (amount <= 0)
                return;

            if (DualWieldConfig.Mechanic.value != SkillMechanic.Blood)
                return;

            if (IsRealMenu() || (NewMovement.Instance != null && NewMovement.Instance.dead))
                return;

            if (isSkillActive && !DualWieldConfig.ChargeWhileActive.value)
                return;

            float required = DualWieldConfig.BloodRequired.value;
            if (currentBlood < required)
            {
                currentBlood = Mathf.Min(required, currentBlood + amount);
            }
        }

        public float GetChargeFillAmount()
        {
            if (IsInfiniteDurationActive())
                return 1f;

            switch (DualWieldConfig.Mechanic.value)
            {
                case SkillMechanic.Reserve:
                    float maxReserve = Mathf.Max(0.1f, DualWieldConfig.ReserveMaxDuration.value);
                    return Mathf.Clamp01(reserveTimeLeft / maxReserve);

                case SkillMechanic.Timed:
                    if (isSkillActive)
                    {
                        float dur = Mathf.Max(0.1f, DualWieldConfig.PowerUpDuration.value);
                        return Mathf.Clamp01(activeTimeRemaining / dur);
                    }
                    if (cooldownRemaining > 0f && cooldownTotal > 0f)
                    {
                        return Mathf.Clamp01((cooldownTotal - cooldownRemaining) / cooldownTotal);
                    }
                    return 1f;

                case SkillMechanic.Kills:
                    if (isSkillActive)
                    {
                        float dur = Mathf.Max(0.1f, DualWieldConfig.PowerUpDuration.value);
                        return Mathf.Clamp01(activeTimeRemaining / dur);
                    }
                    return Mathf.Clamp01((float)currentKills / Mathf.Max(1, DualWieldConfig.KillsRequired.value));

                case SkillMechanic.Blood:
                    if (isSkillActive)
                    {
                        float dur = Mathf.Max(0.1f, DualWieldConfig.PowerUpDuration.value);
                        return Mathf.Clamp01(activeTimeRemaining / dur);
                    }
                    return Mathf.Clamp01(currentBlood / Mathf.Max(1f, DualWieldConfig.BloodRequired.value));

                default:
                    return 1f;
            }
        }

        public Color GetStateColor()
        {
            if (IsInfiniteDurationActive())
                return DualWieldConfig.InfiniteDurationColor.value;

            if (isSkillActive)
                return DualWieldConfig.ActiveColor.value;

            return CanActivate() ? DualWieldConfig.ReadyColor.value : DualWieldConfig.ChargingColor.value;
        }

        public string GetLegacyStatusText()
        {
            string stackSuffix = (isSkillActive && activeModDualWields.Count > 1) ? $" (x{activeModDualWields.Count})" : string.Empty;

            if (IsInfiniteDurationActive())
                return (isSkillActive ? "Active!" : "Ready!") + stackSuffix;

            switch (DualWieldConfig.Mechanic.value)
            {
                case SkillMechanic.Reserve:
                    return $"{reserveTimeLeft:F1}s{stackSuffix}";

                case SkillMechanic.Timed:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    if (cooldownRemaining > 0f)
                        return $"{cooldownRemaining:F1}s";
                    return "Ready!";

                case SkillMechanic.Kills:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    if (currentKills >= DualWieldConfig.KillsRequired.value)
                        return "Ready!";
                    return $"{currentKills}/{DualWieldConfig.KillsRequired.value}";

                case SkillMechanic.Blood:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    float bloodReq = Mathf.Max(1f, DualWieldConfig.BloodRequired.value);
                    if (currentBlood >= bloodReq)
                        return "Ready!";
                    return $"{(currentBlood / bloodReq * 100f):F0}%";

                default:
                    return "Ready!";
            }
        }

        public string GetCompactStatusText()
        {
            string stackSuffix = (isSkillActive && activeModDualWields.Count > 1) ? $" x{activeModDualWields.Count}" : string.Empty;

            if (IsInfiniteDurationActive())
                return (isSkillActive ? "ON" : "RDY") + stackSuffix;

            switch (DualWieldConfig.Mechanic.value)
            {
                case SkillMechanic.Reserve:
                    return $"{reserveTimeLeft:F1}s{stackSuffix}";

                case SkillMechanic.Timed:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    if (cooldownRemaining > 0f)
                        return $"{cooldownRemaining:F1}s";
                    return "RDY";

                case SkillMechanic.Kills:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    if (currentKills >= DualWieldConfig.KillsRequired.value)
                        return "RDY";
                    return $"{currentKills}/{DualWieldConfig.KillsRequired.value}";

                case SkillMechanic.Blood:
                    if (isSkillActive)
                        return $"{activeTimeRemaining:F1}s{stackSuffix}";
                    float bloodReq = Mathf.Max(1f, DualWieldConfig.BloodRequired.value);
                    if (currentBlood >= bloodReq)
                        return "RDY";
                    return $"{(currentBlood / bloodReq * 100f):F0}%";

                default:
                    return "RDY";
            }
        }

        private void UpdateLegacyUI()
        {
            if (legacyCanvas == null || legacyActiveIcon == null || legacyInactiveIcon == null || legacyTimerText == null || legacyCanvasGroup == null)
                return;

            if (DualWieldConfig.HudStyleSetting.value != HudStyle.Legacy || HideUI.Active)
            {
                SetLegacyUIVisibility(false);
                return;
            }

            if (Time.time - sceneLoadTime < 2.5f)
            {
                SetLegacyUIVisibility(false);
                return;
            }

            if (!uiFadeInStarted)
            {
                uiFadeInStarted = true;
                legacyCanvasGroup.alpha = 0f;
                SetLegacyUIVisibility(true);
            }

            if (legacyCanvasGroup.alpha < 1f)
            {
                legacyCanvasGroup.alpha = Mathf.Min(1f, legacyCanvasGroup.alpha + Time.deltaTime * 2f);
            }

            if (DualWieldConfig.LegacyXPosition.value != lastLegacyX ||
                DualWieldConfig.LegacyYPosition.value != lastLegacyY ||
                DualWieldConfig.LegacyScale.value != lastLegacyScale)
            {
                UpdateLegacyUIPosition();
            }

            float fill = GetChargeFillAmount();
            bool ready = CanActivate();

            legacyActiveIcon.fillAmount = fill;
            legacyInactiveIcon.gameObject.SetActive(!ready && fill < 0.999f || isSkillActive);
            legacyTimerText.text = GetLegacyStatusText();
            legacyTimerText.color = IsInfiniteDurationActive()
                ? DualWieldConfig.InfiniteDurationColor.value
                : (isSkillActive ? DualWieldConfig.ActiveColor.value : (ready ? Color.yellow : Color.white));
        }

        private void SetLegacyUIVisibility(bool visible)
        {
            if (legacyCanvas != null)
                legacyCanvas.enabled = visible;
        }

        public static bool IsRealMenu()
        {
            if (SceneHelper.CurrentScene == null)
                return true;

            string[] realMenus = { "Intro", "Bootstrap", "Main Menu", "Level 2-S", "Intermission1", "Intermission2" };
            return realMenus.Contains(SceneHelper.CurrentScene);
        }

        public static bool IsPauseMenu()
        {
            return MonoSingleton<OptionsManager>.Instance != null &&
                   MonoSingleton<OptionsManager>.Instance.paused &&
                   !IsRealMenu();
        }

        public void ResetSkill(bool endPowerUpMeter)
        {
            EndModDualWields(endPowerUpMeter);

            cooldownRemaining = 0f;
            cooldownTotal = 0f;
            activeTimeRemaining = 0f;
            reserveTimeLeft = DualWieldConfig.ReserveMaxDuration.value;
            currentKills = 0;
            currentBlood = 0f;

            if (legacyActiveIcon != null)
                legacyActiveIcon.fillAmount = GetChargeFillAmount();

            if (legacyInactiveIcon != null)
                legacyInactiveIcon.gameObject.SetActive(!CanActivate());

            if (legacyTimerText != null)
                legacyTimerText.text = GetLegacyStatusText();

            DualWieldBarHud.RefreshAllVisibility();
        }
    }

    [HarmonyPatch(typeof(OptionsMenuToManager), "RestartCheckpoint")]
    public static class CheckpointRestartPatch
    {
        [HarmonyPrefix]
        public static void OnCheckpointRestart()
        {
            if (DualWieldMod.Instance != null)
            {
                DualWieldMod.Instance.ResetSkill(false);
            }
        }
    }

    [HarmonyPatch(typeof(NewMovement), "GetHurt")]
    public static class PlayerDeathPatch
    {
        [HarmonyPostfix]
        public static void OnPlayerDeath()
        {
            if (NewMovement.Instance != null && NewMovement.Instance.dead && DualWieldMod.Instance != null)
            {
                DualWieldMod.Instance.ResetSkill(false);
            }
        }
    }

    [HarmonyPatch(typeof(EnemyIdentifier), "ProcessDeath")]
    public static class EnemyDeathPatch
    {
        [HarmonyPrefix]
        public static void Prefix(EnemyIdentifier __instance, out bool __state)
        {
            __state = __instance != null && !__instance.dead;
        }

        [HarmonyPostfix]
        public static void Postfix(EnemyIdentifier __instance, bool __state)
        {
            if (__state && __instance != null && __instance.dead && DualWieldMod.Instance != null)
            {
                DualWieldMod.Instance.OnEnemyKilled();
            }
        }
    }

    public static class BloodHealTracker
    {
        public static int Depth;
    }

    [HarmonyPatch(typeof(Bloodsplatter), "Collide")]
    public static class BloodsplatterCollidePatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            BloodHealTracker.Depth++;
        }

        [HarmonyFinalizer]
        public static void Finalizer()
        {
            if (BloodHealTracker.Depth > 0)
                BloodHealTracker.Depth--;
        }
    }

    [HarmonyPatch(typeof(Bloodsplatter), "CreateBloodstain")]
    public static class BloodsplatterCreateBloodstainPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            BloodHealTracker.Depth++;
        }

        [HarmonyFinalizer]
        public static void Finalizer()
        {
            if (BloodHealTracker.Depth > 0)
                BloodHealTracker.Depth--;
        }
    }

    [HarmonyPatch(typeof(NewMovement), "GetHealth")]
    public static class PlayerBloodHealPatch
    {
        [HarmonyPrefix]
        public static void Prefix(NewMovement __instance, out int __state)
        {
            __state = __instance != null ? __instance.hp : 0;
        }

        [HarmonyPostfix]
        public static void Postfix(NewMovement __instance, int health, int __state)
        {
            if (BloodHealTracker.Depth <= 0 || DualWieldMod.Instance == null || __instance == null || __instance.dead)
                return;

            int gained = DualWieldConfig.BloodOnlyActualHeal.value
                ? Mathf.Max(0, __instance.hp - __state)
                : Mathf.Max(0, health);

            if (gained > 0)
            {
                DualWieldMod.Instance.OnBloodRegained(gained);
            }
        }
    }
}
