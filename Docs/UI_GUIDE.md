# Curve-Dash UI Guide

Rules for every player-facing screen. Code-built screens go through `UIKit` / `UITheme`
(`Assets/Scripts/UI/Hud/`); prefab UI comes from the Synty *Interface Fantasy Warrior HUD* pack.
When a rule here and existing code disagree, follow this guide and fix the code.

Player-facing text is **English**.

---

## 1. Canvas and units

- Every canvas: `UIKit.Canvas` → Screen Space Overlay, **Scale With Screen Size 1920×1080, match 0.5**.
- With match 0.5 the canvas size in *reference units* depends on the screen. All sizes in this guide are reference units.

| Screen | Canvas size (units) | What it means |
|---|---|---|
| PC 1920×1080 | 1920 × 1080 | the design target |
| Phone landscape 2778×1284 | ~2120 × 980 | **only ~980 tall**: vertical space is the scarce one |
| Phone portrait 1080×1920 | 1080 × 1920 | **only 1080 wide**: nothing fixed may be wider than ~1040 |

- Design at 1920×1080, then **check portrait 1080×1920** (the capture tool does both, see §9).
- Respect the notch: modal content goes under `SafeArea.Create(...)`; HUD content under the `SafeArea` root.

## 2. Type scale

Fonts: body **Texturina SemiBold** (`UITheme.Font`), headers **Grenze SemiBold** (`UITheme.HeaderFont`, gold).
Use only these sizes:

| Token | Size | Use |
|---|---|---|
| Display | 46 | modal title ("Choose a Boon") |
| Title | 36 | card / item name, screen title |
| Section | 32 | column header ("Skill Slots") |
| Button | 28–30 | primary button label |
| Body | 24 | descriptions, mod lines, list rows |
| Small | 20 | secondary info, hints, subtitles |
| Micro | 18 | tags inside a dense row only (level, "slot 2") |

- **Nothing below 18.** On a phone 18 units is already ~2.4 mm.
- Long names wrap: give name texts `minHeight` only (set `preferredHeight = -1`), never a fixed height.
- Numbers that change (DPS, gold, charges) use the same size as their label; colour carries the meaning, not size.

## 3. Spacing scale

8-based: **4 · 8 · 12 · 16 · 24 · 32 · 48**.

| Where | Value |
|---|---|
| Inside a dense row (icon ↔ text) | 8–12 |
| Between rows of a list | 8 |
| Between cards / columns | 16–24 |
| Panel padding | 24–32 (card), 32–40 (column) |
| Modal panel to screen edge | ≥ 20 each side |

## 4. Colour

### Surfaces (from `UITheme`)
| Token | Value | Use |
|---|---|---|
| Panel | `PanelColor` navy `(0.05,0.08,0.13)` | every panel / card |
| Slot | `SlotColor` `(0.03,0.07,0.13)` | icon cells |
| Dim | black, alpha 0.72–0.8 | behind modals |

### Text
| Token | Hex | Use |
|---|---|---|
| Text | `UITheme.TextColor` (#f7edd6) | default |
| Gold | `UITheme.Gold` / #f5d17f | headers, highlights, "slot N" |
| Muted | #8a93a3 | secondary info, hints |
| Disabled | #6d7480 | locked / empty |
| Positive | #7fdc7f (strong) · #9bd88f (mods) | gains, bonuses, "Empty slot" |
| Negative | #e07070 (strong) · #ff9a8a (soft) | losses, monster buffs, errors |
| Value | #ffe28a | key numbers (damage range, recovery) |

### Rarity (one source per system — never re-type these colours)
| System | Source | Normal / Common | Magic / Rare | Rare / Epic | Unique |
|---|---|---|---|---|---|
| Items | `ItemTooltipText.RarityColor` | white | Magic blue (0.35,0.55,1) | Rare yellow (1,0.85,0) | brown-orange (0.68,0.38,0.16) |
| Boons | `BoonCatalog.RarityColor` | Common blue (0.55,0.72,1) | Rare yellow (0.98,0.85,0.35) | Epic orange (0.93,0.55,0.2) | – |
| Gems | `GemPickUI` | Skill gem blue (0.55,0.78,1) | Support gem green (0.6,0.9,0.6) | – | – |

### Buttons (accent = meaning)
| Meaning | Colour |
|---|---|
| Confirm / pick / take | green `(0.22,0.48,0.26)` |
| Neutral / navigation | navy `(0.10,0.16,0.27)` |
| Secondary action (reroll) | blue `(0.22,0.32,0.52)` |
| Destructive (salvage, destroy, remove) | red `(0.45–0.50,0.18–0.24,0.18–0.22)` |
| Craft | brown `(0.30,0.26,0.20)` |

Contrast: body text on navy panels must be Text, Gold or a token above — never Muted for anything the player must read to decide.

## 5. Touch targets

- **Minimum 88×88 units** for anything tappable (≈ 9 mm on a phone). Buttons: `UIKit.Button(..., minHeight: 88+)`; icon cells and sockets ≥ 88.
- At least **12 units** between neighbouring tap targets.
- Primary action of a modal: ≥ 92 tall, full card width.
- Destructive actions need a second tap (see Reset in `PassiveTreeScreen`) or an undo.
- Non-interactive graphics: `raycastTarget = false` (`UIKit.Text` / `Icon` already do).

## 6. Synty sprites and prefabs

| Element | Asset | How |
|---|---|---|
| Panel background | `Sprites/HUD/SPR_HUD_FantasyWarrior_Box_Medium_Gradient01` | `UITheme.Panel` (via `UIKit.Panel`) |
| Panel / button frame | `Sprites/FantasyWarrior/SPR_FantasyWarrior_Frame_Box15` | drawn by `UITheme.Decorate` |
| Icon cell frame | `Sprites/FantasyWarrior/SPR_FantasyWarrior_Frame_Box18_Variant02` | `UIKit.Slot` |
| Gem socket (diamond) | `Prefabs/ActionBar/_Parts/Button_FantasyWarrior_HotBar_Item04` → `Resources/UI/GemSlot.prefab` | `GemSlotWidget.Create` |
| Flask slot (square + hotkey) | `Prefabs/ActionBar/HUD_FantasyWarrior_HotBar01` | `GameHudBuilder.BuildFlaskBar` |
| Skill bar, life/mana globes | `ARPGBar02` | `GameHudBuilder` |
| Banners, level-up, boss bar | `Objectives_Story_Location`, `Popups_Notifications`, `NPC_HealthBars_EnemyData` | `GameHudBuilder` |

All theme sprites are set in `Resources/UI/UITheme.asset` (built by *Curve-Dash/UI/Build UI Theme*).
Before drawing something new, look for a Synty part first (`Assets/Synty/InterfaceFantasyWarriorHUD/Prefabs/`).
Prefabs used at runtime are copied into `Resources/UI/` by an editor builder; never load from `Assets/Synty` at runtime.

## 6b. Packages first

**Use what the installed packs already provide before building anything by hand.** Order of preference:
1. A Synty prefab or part (`Assets/Synty/InterfaceFantasyWarriorHUD/Prefabs/`), copied into `Resources/UI/` by an editor builder.
2. A Synty sprite through `UITheme` / `UIKit`.
3. Another installed pack (below).
4. Only then a procedural element (plain `Image`, generated sprite), and say why in a code comment.

| Need | Use |
|---|---|
| Buttons | `_CommonComponents/Button_FantasyWarrior_Simple01` (animated states) or `UIKit.Button` (themed) |
| Labels / headers | `_CommonComponents/Label_FantasyWarrior_Header`, `_Body`, `_SemiBold` (TMP + Synty fonts) |
| Sliders / bars | `_CommonComponents/Slider_FantasyWarrior_Horizontal` / `_Vertical`, `Player_Health_Equipment/*Bar*` |
| Tooltip / info box | `Popups_Notifications/HUD_FantasyWarrior_Tooltip01` |
| Choice lists | `Objectives_Story_Location/HUD_FantasyWarrior_Event_DialogueChoices01/02` |
| Stat rows | `Player_Health_Equipment/HUD_FantasyWarrior_StatsList0x` + `StatsList_Item0x` |
| Icon slots | HotBar items (`ActionBar/_Parts/Button_FantasyWarrior_HotBar_Item01..05`) |
| Toasts / events | `Popups_Notifications`, `Log/HUD_FantasyWarrior_EventLog01` |
| Stat icons | `Sprites/Icons_Stats` (48) |
| Element icons (fire, cold, lightning, chaos …) | `Sprites/Icons_Elements` (18) |
| Buff / debuff icons | `Sprites/Icons_Status` (111) |
| Currency / resources | `Sprites/Icons_Resources` (165) |
| Item type icons | `Sprites/Icons_Inventory` (62), `Sprites/Icons_Weapons` (400) |
| Input hints | `Sprites/Icons_Input` (497) |
| Screen FX (damage, heal) | `Prefabs/FullscreenFX` |
| Frames / backgrounds (alternative style) | `Assets/GUI_Parts/Gui_parts` (frames, HP bar, mini frames) |
| Inventory grid / drag and drop | GDS Inventory Framework (`Assets/GDS/`) |

Every icon next to a stat, element or currency should come from these sets rather than a text-only label.
At runtime get them with `UITheme.Icon("fire")` (keys and sprites in `GameHudBuilder.IconPaths`; add a key there and
run *Curve-Dash/UI/Build UI Theme*). Items without their own icon use `ItemTooltipText.IconOf` (item-type icon).

## 7. Layout: portrait and landscape

- Decide with `UIKit.Portrait` when building. `GameScreen` subclasses read `Portrait` in `Refresh`; the base class rebuilds the screen when the phone rotates.
- **Landscape:** columns side by side (list left, details/inventory right).
- **Portrait:** stack columns top → bottom; the primary content first; split height with `flexibleHeight` weights and `preferredHeight = 0`.
- **Modals:** stretch horizontally with ≥ 20 margin and cap the size with `UIKit.Fit(panel, maxW, maxH)`; never a fixed `sizeDelta` wider than 1040.
- **Rows of cards:** equal widths: card `LayoutElement.preferredWidth = 0`, `flexibleWidth = 1`, `minWidth = 0`, otherwise the longest text wins.
- Lists that can grow use `UIKit.Scroll` (ScrollRect + RectMask2D + ContentSizeFitter on Content).
- HUD: bottom centre is the skill bar; flasks sit above it; objectives top left; menu buttons top right. Nothing else at the bottom edge.

## 8. Behaviour

- Modals pause the game (`GamePause.Request/Release`) and are stacked by sorting order: HUD 480 < screens < loot 32000 < gem 32200 < boon 32500.
- Every modal has one obvious primary action; a screen always has a close button top right.
- Feedback for every tap: state change on screen or a toast (`ShowToast`, 2.5 s).
- Locked things say *why* and *when* they open ("Opens after 1 more act").
- Animators on UI used while paused: `updateMode = UnscaledTime`.

## 9. Checking a change

1. Run **Curve-Dash/UI/Capture All Screens** (`UIScreenCapture`, play mode) — it saves every screen at 1080×1920 and 1920×1080 to `Temp/UICaptures/`.
2. Check each capture against this guide: sizes ≥ 18, targets ≥ 88, nothing clipped or overflowing, rarity colours from their source, portrait stacks.
3. Record open problems in `Docs/UI_Issues.md`.
