# Ultrakill Dual Wield Skill Mod

This mod for ULTRAKILL adds a customizable Dual-Wield power-up skill with multiple charge mechanics, early cancellation, and two HUD styles.

![Dual Wield Skill Icon](https://github.com/user-attachments/assets/cef4d9a9-ca35-441a-be1e-c0753796514c)

![Dual Wield Skill Preview](https://github.com/user-attachments/assets/30088ac3-8608-4224-b2d1-cc11986c0ba9)

## ⚠️ Warning
For the mod to function correctly with newer ULTRAKILL updates, please set `HideManagerGameObject = true` in **BepInEx.cfg**.

## Features
- **Configurable Activation & Early Cancel Keys**: Both default to `B` and can be rebound independently in Plugin Configurator.
- **Stackable Power-Ups** (enabled by default):
  - Stack additional Dual-Wield instances while already active (hold the key for `0.35s` to stack and tap to cancel if activate and cancel share the same bind, or press activate again if bound separately).
  - Toggle **Scale Usage With Stacks** to make drain scale linearly (`x2`, `x3`, etc.) or stay at `x1`, with a configurable **Max Stacks** limit.
- **4 Selectable Skill Mechanics**:
  - **Reserve (Energy Bar)**: Energy bar that only drains while Dual-Wield is active and refills passively when inactive. Cancel early to save the remaining bar.
  - **Timed (Classic Cooldown)**: Original fixed duration + cooldown behavior.
  - **Kills (Charge by Killing)**: Kill enemies to charge the skill bar.
  - **Blood (Charge by Healing)**: Regain blood to charge the skill bar.
  - **Infinite Duration**: Toggle to use Dual-Wield indefinitely until manually canceled (shown with the blue Infinite Duration color).
- **2 Selectable HUD Styles**:
  - **New (Side Bar - Left)**: Slim vertical bar matching ULTRAKILL's native HUD style, placed to the left of the weapon HUD with a customizable vector dual-pistol icon (`Assets/Dual Wield Skill Icon New.svg`), Alt HUD and Colorless Alt HUD support, and customizable colors, scale, and offsets.
  - **Old (Floating Icon)**: The classic floating icon HUD with customizable position and size.
- Full support for **No Weapon Cooldown** and **Infinite Power-Ups** cheats (uses the **Infinite Duration Color**).

## Installation with Thunderstore
1. Visit the [Thunderstore Website](https://www.overwolf.com/app/Thunderstore-Thunderstore_Mod_Manager) then download the app and install it.
2. Visit the [Thunderstore Dual Wield Skill Page](https://thunderstore.io/c/ultrakill/p/ReFraX/Dual_Wield_Skill).
3. Click "Install with Mod Manager" and launch the game modded.

## Manual Installation
1. Download the latest release from the [Releases](https://github.com/ReFraX32/Ultrakill-Dual-Wield-Skill-Mod/releases) page.
2. Extract `Dual.Wield.Skill.zip`.
3. Copy the contents into your `BepInEx/plugins` directory.

## Configuration
1. Install [Plugin Configurator](https://thunderstore.io/c/ultrakill/p/EternalsTeam/PluginConfigurator/) in your `BepInEx/plugins` directory.
2. In-game, open **Options → Plugin Config → Dual Wield Skill** to configure controls, skill mechanic, HUD style, colors, and layout.

## Requirements
- [BepInEx](https://thunderstore.io/c/ultrakill/p/BepInEx/BepInExPack/)
- [Plugin Configurator](https://thunderstore.io/c/ultrakill/p/EternalsTeam/PluginConfigurator/)

## Credits
- Developed by ReFraX.
- Special thanks to the ULTRAKILL developers.
- Special thanks to eternalUnion / EternalsTeam for Plugin Configurator.
