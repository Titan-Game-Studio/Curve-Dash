# Curve-Dash UI Issues

Review of every screen captured by **Curve-Dash/UI/Capture All Screens** (`Temp/UICaptures/`), at phone portrait
1080×1920 and landscape 1920×1080, plus a phone landscape spot check at 2778×1284. Checked against
[UI_GUIDE.md](UI_GUIDE.md). Review date: 2026-12-03.

**Status (2026-12-03):** every 🔴 Critical and 🟡 Moderate item is fixed (rows marked ✅); only 🟢 Minor polish is open. Fixes and
shared helpers: `UIKit.Fit` / `FitBox` for modals, `UIKit.Portrait` and `GameScreen.Portrait` (screens rebuild on
rotation), `UIKit.Scroll` for long lists, `DebugTriggerSkin` for the SRDebugger square, and Synty icons by key
through `UITheme.Icon` (table in `GameHudBuilder.IconPaths`, rebuilt by Curve-Dash/UI/Build UI Theme) with
`ItemTooltipText.IconOf` as the item-type fallback.

Severity: 🔴 **Critical**: content is unreadable, clipped or can't be used. 🟡 **Moderate**: it works, but it breaks
the guide or slows the player down. 🟢 **Minor**: polish.

## Overall impression

The Synty frame style hangs together well in landscape. Gold headers, navy panels and green/blue/red action buttons
read clearly. Portrait is broken on almost every screen. Most screens are built from fixed widths of 500 to 1640
units, and the canvas is only 1080 units wide in portrait. The biggest win is one shared fix: modals that stretch
and cap their width, and columns that stack in portrait. That fix covers six screens. After that, most screens are
too text-heavy. The installed icon sets (stats, elements, currencies) are barely used.

---

## Priority recommendations

1. **Make every modal and screen fit in portrait** (Loot, Boon, Map, Stats, Gear, Tree). Use `UIKit.Fit` (stretch and cap)
   for modals, and the `SkillsScreen` portrait vertical stack for multi-column screens. (UI_GUIDE §7)
2. **Remove the grey or white square in the top-left corner** that shows on every capture. It covers the objectives
   banner. It is probably the SRDebugger trigger or an Image with no sprite.
3. **Raise every text size to at least 18** and **every tap target to at least 88**: the HUD numbers, tree labels,
   gear flask cells and the HUD flask labels. (§2, §5)
4. **Stop text from clipping and overlapping inside cards.** Loot mod lists hide behind the craft row, map mod text
   runs into the frame, and the stats rows overlap. Give text `minHeight` only and let lists scroll. (§2, §7)
5. **Use the packs before adding more text.** Put `Icons_Stats`, `Icons_Elements` and `Icons_Resources` next to stats,
   resistances and currencies. Build stat rows from `StatsList_Item0x`, and build tooltips from `Tooltip01`. (§6b)

---

## All screens

| Finding | Severity | Recommendation |
|---|---|---|
| A ~144-unit grey square (white on the HUD) sits in the top-left corner on every capture and overlaps the Act banner | ✅ Fixed | Find the object (likely the SRDebugger entry trigger or an empty `Image`). Hide it in release builds, or move it under the safe area and make it transparent |
| The "ATK" / "AUTO" labels under the skill bar are cut off by the bottom screen edge and show through behind every modal | ✅ Fixed | Move the labels above the slots, or raise the bar by at least 24. The HUD must stay inside `SafeArea` (§1) |
| Screens use legacy `UnityEngine.UI.Text` and hand-built labels, not the Synty TMP `Label_*` prefabs | 🟢 Minor | Move new screens to the `_CommonComponents/Label_FantasyWarrior_*` prefabs. Move old ones when they are touched (§6b) |

## 01 HUD

| Finding | Severity | Recommendation |
|---|---|---|
| All three flask labels read "ON" (auto-use state), which says nothing about the flask or its charges | ✅ Fixed | Show the hotkey (1/2/3) or the charge count. Show auto-use as a small icon from `Icons_Status` |
| Life and mana globe numbers ("380/940", "ES 184"), the XP line ("Lv 27 · 1356/1819") and the hotkeys are about 14–16 units | ✅ Fixed | Make them at least 18, at least 20 for the globes. Use `Value` colour for the numbers (§2) |
| Objectives rows (Wave, Monsters left, Monster level) are about 18 units, with radio-button style markers that look tappable | 🟢 Minor | Body 20–24. Swap the empty circles for `Icons_Stats` icons (wave, skull, level) |
| Menu buttons (Stats, Gear, Skills, Tree, Map) are about 70 tall | ✅ Fixed | At least 88 tall with 12 between them. Add an icon from `Icons_Inventory` / `Icons_Stats` to each so portrait can drop to icon-only buttons |

## 02 Stats (CharacterScreen)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** three columns squeezed into 1080 units. Attribute names break mid-word ("Stren gth", "Dexter ity", "Intellige nce") | ✅ Fixed | Stack the columns in portrait: attributes, then offence, then defence. Each one scrolls (§7) |
| **Portrait:** rows overlap each other (Life/Mana numbers, Evasion, "Uses per second"/"Critical chance", Cold/Lightning Resistance) | ✅ Fixed | Rows need `minHeight` with `preferredHeight = -1` and must sit in a `UIKit.Scroll` |
| **Landscape (phone 2778×1284):** lists are cut off at the bottom with no scroll | ✅ Fixed | Same scroll fix. The canvas is only ~980 tall on phones (§1) |
| A legacy "All Stats" list repeats the grouped values | ✅ Fixed | Remove it, or fold it behind a "Details" toggle |
| Stat rows are text only | ✅ Fixed | Use `StatsList_Item0x` rows with `Icons_Stats` icons, and `Icons_Elements` for the resistances (§6b) |

## 03 Gear (EquipmentScreen)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** the item detail panel shrinks to about 50 units wide and shows one word per line | ✅ Fixed | Stack it in portrait: paper doll on top, details below (or a `Tooltip01` popup on tap) |
| **Portrait:** the paper doll sits off-centre | ✅ Fixed | Centre it in its column |
| Flask cells are about 70 units, below the 88 minimum | ✅ Fixed | Slots at least 88 (§5) |
| **Landscape:** a large empty detail panel shows when nothing is selected | 🟢 Minor | Show a hint ("Tap an item to compare") or the character summary there |

## 04 Skills (SkillsScreen)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** the slot number badge overlaps the frame corner | 🟢 Minor | Pad the header row by 8–12 |
| Locked slot rows are as tall as open ones and push the content down | ✅ Fixed | Collapse locked rows to one line: "Slot 4 · Opens at level 30" (§8 says locked things show why and when) |
| Locked-row text is Muted on navy, so it is hard to read | 🟢 Minor | Use `Disabled` for the frame and `Text` for the "opens at…" line (§4) |

## 05 Passive Tree (PassiveTreeScreen)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** the tree viewport is only about 400 units wide, so nodes are clipped. The info panel takes half the width and is mostly empty | ✅ Fixed | Stack in portrait: the tree on top (weight about 0.7), the info panel below (about 0.3) |
| Node labels are about 12–14 units and overlap the nodes ("W*rr*ior", "Ran*g*er", "Spell*b*lade", "Heart of *t*he Grove"). The top label "Overcharge" is clipped by the viewport | ✅ Fixed | Labels at least 18, placed below the node with a dark backing (or drawn on hover/tap only). Pad the viewport so the outer nodes fit at the default zoom |
| **Landscape:** the info panel is empty from "Tap a node…" down to the Reset button | 🟢 Minor | Show allocated totals or a short legend there. Use `Tooltip01` for the node details |
| "Gold: 50" sits small under the Reset button, and it is the number that decides whether Reset is allowed | ✅ Fixed | Show gold with an `Icons_Resources` coin icon at Body size, next to the Reset cost. Grey out Reset when gold is too low |

## 06 Map Modifiers (MapModsScreen)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** fixed 500-unit cells × 2 columns plus the summary column overflow the 1080 width. The summary column is off-screen | ✅ Fixed | Portrait: one column of cards with `flexibleWidth`. The "Next run" summary goes above the list |
| Card text wraps into the bottom frame ("…better loot *rarity*" overlaps the frame) | ✅ Fixed | Cards size to their content (`minHeight` and padding of at least 24). No fixed cell height |
| The chosen state is only a tint plus a small "(on)" | ✅ Fixed | Add a gold frame and a check icon (`Icons_Status`). Show "2 / 3 chosen" in the header |
| **Landscape:** the grid leaves a large empty area at the bottom. The hint sits at the bottom of the summary with an empty middle | 🟢 Minor | Move the hint under the "Next run" header. Let the cards grow, or make them a scroll list |
| Monster buffs vs rewards show only by red/green colour | 🟢 Minor | Add `Icons_Status` icons (skull / chest) so the meaning does not rest on colour alone (accessibility) |

## 07 Loot pick (LootOfferUI)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** the fixed 1640-unit panel overflows both sides. Cards, the currency bar and Reroll/Salvage are cut off | ✅ Fixed | Use the stretch + `MaxWidth` pattern. In portrait, stack the cards vertically or make a horizontal snap scroll |
| **Landscape:** mod lists run under the craft-currency row and are hidden ("+16.29 Added Mana…", "…Critical Ch…") | ✅ Fixed | Put mods in a scroll area above the craft row, or move the craft row to the card's back/tooltip |
| "Replaces Skyforth" overlaps "DPS -1 (-0.3%)" on the Titan Greaves card | ✅ Fixed | Text needs `minHeight` with `preferredHeight = -1`. No fixed-height lines |
| Each card repeats the full currency row (Reforge 135, Empower 49, Refine 109), and the bottom bar shows the same counts again | ✅ Fixed | Keep the counts only in the bottom bar. Give each card small craft buttons with an icon only |
| One card shows an empty item frame (Heavy Club has no icon) | ✅ Fixed | Fall back to an `Icons_Weapons` / `Icons_Inventory` sprite chosen by item type |

## 08 Gem pick (GemPickUI)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** "Level 1" overlaps the "Links to…" destination line | ✅ Fixed | Give the description `minHeight` with `preferredHeight = -1` and a spacer, or put level on the type line ("SUPPORT GEM · Lv 1") |
| Works in both orientations; the cards share width equally | ✅ | Use this as the reference modal for the fixes above |

## 09 Boon pick (RunBoonUI)

| Finding | Severity | Recommendation |
|---|---|---|
| **Portrait:** the fixed 1500-unit panel overflows, and the side cards are cut off | ✅ Fixed | Stretch + `MaxWidth`, equal-width cards (`preferredWidth = 0`), names that wrap |

---

## What works well

- The style is consistent: Frame_Box15 panels, gold Grenze headers and coloured action buttons give every modal the
  same look.
- Button colours follow their meaning: green Pick/Take, blue Reroll, red Salvage/Reset.
- Rarity colours come from one source, and the loot cards show them correctly (Rare yellow, Magic blue, Unique
  orange).
- The gem pick and skills screens already handle portrait. They are the patterns to copy.
- The HUD layout follows §7: skill bar bottom centre, flasks above it, objectives top left, menu top right.

## Not issues (save state during capture)

- The Narrow Path keystone (skill slot cap 2) and the 3 active map modifiers come from the test save, not from a bug.
