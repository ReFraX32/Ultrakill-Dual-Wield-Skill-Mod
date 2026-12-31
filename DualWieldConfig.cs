using PluginConfig.API;
using PluginConfig.API.Decorators;
using PluginConfig.API.Fields;
using System;
using UnityEngine;

namespace DualWieldSkill
{
    public enum SkillMechanic
    {
        Reserve,
        Timed,
        Kills,
        Blood
    }

    public enum HudStyle
    {
        New,
        Legacy
    }

    public static class DualWieldConfig
    {
        public static PluginConfigurator Config { get; private set; }

        // Keybinds
        public static KeyCodeField ActivateKey;
        public static KeyCodeField CancelKey;

        // Mechanic Selection
        public static EnumField<SkillMechanic> Mechanic;
        public static BoolField InfiniteDuration;
        public static BoolField AllowStacking;

        // Stacking Settings
        private static ConfigDivision stackDivision;
        public static BoolField StackScalesUsage;
        public static IntField MaxStacks;

        // Reserve Settings
        private static ConfigDivision reserveDivision;
        public static FloatField ReserveMaxDuration;
        public static FloatField ReserveRefillRate;
        public static FloatField ReserveMinThreshold;

        // Shared Duration (Timed, Kills, Blood)
        private static ConfigDivision activeDurationDivision;
        public static FloatField PowerUpDuration;

        // Timed Settings
        private static ConfigDivision timedDivision;
        public static FloatField CooldownTime;

        // Kills Settings
        private static ConfigDivision killsDivision;
        public static IntField KillsRequired;

        // Blood Settings
        private static ConfigDivision bloodDivision;
        public static FloatField BloodRequired;
        public static BoolField BloodOnlyActualHeal;

        // Shared Charge Setting (Kills & Blood)
        private static ConfigDivision chargeWhileActiveDivision;
        public static BoolField ChargeWhileActive;

        // HUD Style & Settings
        public static EnumField<HudStyle> HudStyleSetting;

        private static ConfigDivision newHudDivision;
        public static FloatSliderField NewHudOffsetX;
        public static FloatSliderField NewHudOffsetY;
        public static FloatSliderField NewHudScale;
        public static BoolField NewHudShowText;
        public static ColorField ReadyColor;
        public static ColorField ActiveColor;
        public static ColorField ChargingColor;
        public static ColorField InfiniteDurationColor;

        private static ConfigDivision legacyHudDivision;
        public static FloatSliderField LegacyXPosition;
        public static FloatSliderField LegacyYPosition;
        public static FloatSliderField LegacyScale;

        public static void Initialize(Sprite pluginIcon, Action<SkillMechanic> onMechanicChanged, Action<bool> onInfiniteDurationChanged, Action<float, float> onTimedCooldownChanged, Action<HudStyle> onHudStyleChanged, Action onSettingsChanged)
        {
            if (Config != null)
                return;

            Config = PluginConfigurator.Create("Dual Wield Skill", DualWieldMod.PluginGuid);
            if (pluginIcon != null)
            {
                Config.icon = pluginIcon;
            }

            // --- Controls ---
            new ConfigHeader(Config.rootPanel, "-- CONTROLS --");
            ActivateKey = new KeyCodeField(Config.rootPanel, "Activate Dual-Wield", "controls.activateKey", KeyCode.B);
            CancelKey = new KeyCodeField(Config.rootPanel, "Cancel Dual-Wield Early", "controls.cancelKey", KeyCode.B);

            new ConfigSpace(Config.rootPanel, 8);

            // --- Mechanic ---
            new ConfigHeader(Config.rootPanel, "-- SKILL MECHANIC --");
            Mechanic = new EnumField<SkillMechanic>(Config.rootPanel, "Mechanic", "gameplay.mechanic", SkillMechanic.Reserve);
            Mechanic.SetEnumDisplayName(SkillMechanic.Reserve, "Reserve (Energy Bar)");
            Mechanic.SetEnumDisplayName(SkillMechanic.Timed, "Timed (Classic Cooldown)");
            Mechanic.SetEnumDisplayName(SkillMechanic.Kills, "Kills (Charge by Killing)");
            Mechanic.SetEnumDisplayName(SkillMechanic.Blood, "Blood (Charge by Healing)");
            InfiniteDuration = new BoolField(Config.rootPanel, "Infinite Duration", "gameplay.infiniteDuration", false);

            // Stacking settings
            AllowStacking = new BoolField(Config.rootPanel, "Allow Stacking", "gameplay.allowStacking", true);
            stackDivision = new ConfigDivision(Config.rootPanel, "division.stacking");
            StackScalesUsage = new BoolField(stackDivision, "Scale Usage With Stacks", "gameplay.stackScalesUsage", true);
            MaxStacks = new IntField(stackDivision, "Max Stacks", "gameplay.maxStacks", 5, 2, 20);

            // Reserve division
            reserveDivision = new ConfigDivision(Config.rootPanel, "division.reserve");
            ReserveMaxDuration = new FloatField(reserveDivision, "Max Reserve Duration (s)", "reserve.maxDuration", 30f, 1f, 600f);
            ReserveRefillRate = new FloatField(reserveDivision, "Refill Rate (s per real s)", "reserve.refillRate", 0.25f, 0.01f, 20f);
            ReserveMinThreshold = new FloatField(reserveDivision, "Minimum Charge to Activate (s)", "reserve.minThreshold", 2f, 0.1f, 60f);

            // Active duration division (Timed, Kills, Blood)
            activeDurationDivision = new ConfigDivision(Config.rootPanel, "division.activeDuration");
            PowerUpDuration = new FloatField(activeDurationDivision, "Power-Up Duration (s)", "gameplay.powerUpDuration", 30f, 1f, 600f);

            // Timed division
            timedDivision = new ConfigDivision(Config.rootPanel, "division.timed");
            CooldownTime = new FloatField(timedDivision, "Cooldown Time (s)", "timed.cooldownTime", 120f, 0f, 1200f);

            // Kills division
            killsDivision = new ConfigDivision(Config.rootPanel, "division.kills");
            KillsRequired = new IntField(killsDivision, "Kills Required", "kills.required", 10, 1, 500);

            // Blood division
            bloodDivision = new ConfigDivision(Config.rootPanel, "division.blood");
            BloodRequired = new FloatField(bloodDivision, "Blood HP Required", "blood.required", 100f, 1f, 5000f);
            BloodOnlyActualHeal = new BoolField(bloodDivision, "Only Count Actual HP Gained", "blood.onlyActualHeal", false);

            // Shared charge-while-active division (Kills & Blood)
            chargeWhileActiveDivision = new ConfigDivision(Config.rootPanel, "division.chargeWhileActive");
            ChargeWhileActive = new BoolField(chargeWhileActiveDivision, "Charge While Active", "charge.whileActive", false);

            new ConfigSpace(Config.rootPanel, 8);

            // --- UI ---
            new ConfigHeader(Config.rootPanel, "-- HUD / UI --");
            HudStyleSetting = new EnumField<HudStyle>(Config.rootPanel, "HUD Style", "ui.style", HudStyle.New);
            HudStyleSetting.SetEnumDisplayName(HudStyle.New, "New (Side Bar - Left)");
            HudStyleSetting.SetEnumDisplayName(HudStyle.Legacy, "Old (Floating Icon)");

            // New HUD division
            newHudDivision = new ConfigDivision(Config.rootPanel, "division.newHud");
            NewHudOffsetX = new FloatSliderField(newHudDivision, "Horizontal Offset", "ui.new.offsetX", new Tuple<float, float>(-600f, 600f), 0f, 0);
            NewHudOffsetY = new FloatSliderField(newHudDivision, "Vertical Offset", "ui.new.offsetY", new Tuple<float, float>(-600f, 600f), 0f, 0);
            NewHudScale = new FloatSliderField(newHudDivision, "HUD Scale", "ui.new.scale", new Tuple<float, float>(0.5f, 2.0f), 1.0f, 2);
            NewHudShowText = new BoolField(newHudDivision, "Show Value Text on Bar", "ui.new.showText", false);
            ReadyColor = new ColorField(newHudDivision, "Ready Color", "ui.new.readyColor", new Color(1f, 100f / 255f, 0f));
            ActiveColor = new ColorField(newHudDivision, "Active / Draining Color", "ui.new.activeColor", new Color(1f, 100f / 255f, 100f / 255f));
            ChargingColor = new ColorField(newHudDivision, "Charging / Low Color", "ui.new.chargingColor", new Color(1f, 0f, 0f));
            InfiniteDurationColor = new ColorField(newHudDivision, "Infinite Duration Color", "ui.new.infiniteDurationColor", new Color(0f, 0f, 1f));

            // Legacy HUD division
            legacyHudDivision = new ConfigDivision(Config.rootPanel, "division.legacyHud");
            LegacyXPosition = new FloatSliderField(legacyHudDivision, "Horizontal Position", "ui.legacy.x", new Tuple<float, float>(-1000f, 1000f), -750f, 0);
            LegacyYPosition = new FloatSliderField(legacyHudDivision, "Vertical Position", "ui.legacy.y", new Tuple<float, float>(-600f, 600f), 400f, 0);
            LegacyScale = new FloatSliderField(legacyHudDivision, "Icon Size", "ui.legacy.scale", new Tuple<float, float>(0.5f, 2.0f), 1.0f, 2);

            // Wire up visibility updates and callbacks
            UpdateMechanicVisibility(Mechanic.value, InfiniteDuration.value, AllowStacking.value);
            UpdateHudVisibility(HudStyleSetting.value);

            Mechanic.postValueChangeEvent += newMechanic =>
            {
                UpdateMechanicVisibility(newMechanic, InfiniteDuration.value, AllowStacking.value);
                onMechanicChanged?.Invoke(newMechanic);
            };

            InfiniteDuration.postValueChangeEvent += isInfinite =>
            {
                UpdateMechanicVisibility(Mechanic.value, isInfinite, AllowStacking.value);
                onInfiniteDurationChanged?.Invoke(isInfinite);
            };

            AllowStacking.postValueChangeEvent += _ =>
            {
                UpdateMechanicVisibility(Mechanic.value, InfiniteDuration.value, AllowStacking.value);
            };

            float prevCooldown = CooldownTime.value;
            CooldownTime.onValueChange += e =>
            {
                prevCooldown = CooldownTime.value;
            };
            CooldownTime.postValueChangeEvent += newVal =>
            {
                onTimedCooldownChanged?.Invoke(prevCooldown, newVal);
            };

            ReserveMaxDuration.postValueChangeEvent += _ => onSettingsChanged?.Invoke();
            KillsRequired.postValueChangeEvent += _ => onSettingsChanged?.Invoke();
            BloodRequired.postValueChangeEvent += _ => onSettingsChanged?.Invoke();

            HudStyleSetting.postValueChangeEvent += newStyle =>
            {
                UpdateHudVisibility(newStyle);
                onHudStyleChanged?.Invoke(newStyle);
            };
        }

        private static void UpdateMechanicVisibility(SkillMechanic mechanic, bool isInfinite, bool allowStacking)
        {
            Mechanic.interactable = !isInfinite;
            stackDivision.hidden = !allowStacking;
            StackScalesUsage.hidden = isInfinite;
            reserveDivision.hidden = isInfinite || mechanic != SkillMechanic.Reserve;
            activeDurationDivision.hidden = isInfinite || mechanic == SkillMechanic.Reserve;
            timedDivision.hidden = isInfinite || mechanic != SkillMechanic.Timed;
            killsDivision.hidden = isInfinite || mechanic != SkillMechanic.Kills;
            bloodDivision.hidden = isInfinite || mechanic != SkillMechanic.Blood;
            chargeWhileActiveDivision.hidden = isInfinite || (mechanic != SkillMechanic.Kills && mechanic != SkillMechanic.Blood);
        }

        private static void UpdateHudVisibility(HudStyle style)
        {
            newHudDivision.hidden = style != HudStyle.New;
            legacyHudDivision.hidden = style != HudStyle.Legacy;
        }
    }
}
