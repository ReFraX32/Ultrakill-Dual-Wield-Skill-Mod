# Ultrakill Dual Wield Mod Project Configuration

This document specifies the build configuration for the Ultrakill Dual Wield Mod project.

## .NET Framework Version

- **Target Framework Version**: .NET Framework 4.7.2

## Output Type

- **Output Type**: Class Library (`Dual Wield Skill.dll`)

## References

- **0Harmony.dll** (from `BepInEx/core`)
- **BepInEx.dll** (from `BepInEx/core`)
- **PluginConfigurator.dll** (from `BepInEx/plugins/EternalsTeam-PluginConfigurator/PluginConfigurator`)
- **PluginConfiguratorComponents.dll** (from `BepInEx/plugins/EternalsTeam-PluginConfigurator/PluginConfigurator`)
- **Assembly-CSharp.dll** (from `ULTRAKILL_Data/Managed`)
- **Unity.TextMeshPro.dll** (from `ULTRAKILL_Data/Managed`)
- **UnityEngine.dll** and required Unity modules (from `ULTRAKILL_Data/Managed`)

## Project Files

- `DualWieldConfig.cs` — Plugin Configurator definitions, enums, and dynamic visibility
- `DualWieldHud.cs` — Slim vertical left-side HUD & Alt HUD readouts
- `DualWieldSkill.cs` — Core mod plugin, skill mechanics, legacy HUD, and Harmony patches
- `Properties\AssemblyInfo.cs` — Assembly metadata
- `Assets\Dual Wield Skill Icon.png`, `Assets\Dual Wield Skill Icon Inactive.png`, & `Assets\Dual Wield Skill Icon New.png` — Embedded resources
- `Assets\Dual Wield Skill Icon New.svg` — Editable vector source for the new HUD icon
