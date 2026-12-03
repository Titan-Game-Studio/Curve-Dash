# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Curve-Dash is an action RPG dungeon crawler (Path of Exile-inspired) built in **Unity 6000.5.8f1** (URP 17.5), targeting mobile and PC. Core namespace: `STG.CurveDash`.

## Architecture

### ECS (Leopotam.EcsLite)

All real-time gameplay lives in ECS systems. `EcsStartup.cs` owns the `EcsWorld` and `EcsSystems` and ticks in LateUpdate.

- **Components** (`Assets/Scripts/Components/`) — pure data structs: `PlayerComponent`, `PlayerStatComponent`, `PlayerCombatComponent`, `EnemyComponent`, `GameStateComponent`, `ViewLinkComponent`, event components (`PlayerHitCrystalEvent`, `EnemyDeadEvent`, etc.)
- **Systems** (`Assets/Scripts/Systems/`) — one concern per system: `CameraFollowSystem`, `CombatSystem`, `BlockSystem` (also spawns monsters), `FallingSystem`, `VfxSystem`, `DeleteEventsSystem`, etc.
- **Event pattern**: create a temporary entity with an event component, process it in the same frame, delete it via `DeleteEventsSystem`.
- **View bridging**: `ViewLinkComponent` holds GameObject/Transform refs; `EntityLinkView` (MonoBehaviour) stores the packed entity so Unity callbacks can find ECS entities.

### Dependency Injection (Zenject / Extenject)

Services and settings are bound via Zenject installers. `GameSettingsInstaller` binds `GameSettings` and `AudioSettings`. Key injectables: `DataManager`, `ShopService`, `AssetManager`, `VfxPoolManager`, `PlayerInventoryService`, `ItemRollService`.

### Settings-Driven Design

`GameSettings` ScriptableObject holds gameplay constants. Catalogs (`ItemCatalog`, `MonsterCatalog`, `WeaponDataCatalog`, `ShopItemCatalog`, `AudioMappingCatalog`) are ScriptableObjects referenced from settings.

## Equipment & Item System

Inventory runs on **GDS Inventory Framework PRO** (`Assets/GDS/`) with game logic in `Assets/Scripts/Inventory/`. Devion Games was removed.

### Key classes
- `PlayerInventoryService` (Zenject singleton): owns the PoE-style shaped `GridBag` (Bag) and the equipment `SetBag` (Equipment), and persists them to UserData. Exposes `Changed`, `EquipmentChanged(slot, prev, cur)` and `Reloaded`, plus `AddNew`, `Equip`, `Unequip`, `Destroy` and `Save`. It enforces hand rules on every equipment change, including GDS drag-and-drop.
- `CurveDashItem` is the runtime item (ItemData + rolled affixes + sockets). `EquipRules` holds slot compatibility and `PreferredSlot`.
- `PlayerView` listens to `EquipmentChanged` and `Reloaded`. It builds weapon, armor, belt and flask visuals, maps hands (MainHand Bow/2H → left, 1H → right; OffHand arrow → right, shield → left, 1H → dual wield), auto-equips arrows for bows, and raises `SocketedSkillsChanged` for the skill bar.
- Stats come from our own system in `STG.CurveDash.Stats` (`StatsManager.Player`, `Attribute`, `StatMod`). `AffixStatMapper` maps affix `StatType` to character-sheet stat names.

### UI (`Assets/Scripts/UI/Inventory/`)
- `CurveDashInventoryStore` (GDS `Store`): ghost drag state, `UiOpen`, and `ItemTapped`. Dropping outside the window or closing it returns the ghost item to the bag.
- `CurveDashInventoryInput`: drag-and-drop through Input System `Pointer.current` (touch + mouse). A tap opens `ItemActionSheet`.
- `CurveDashInventoryWindow`: binds `GridBagView` and `SetBagView`, and runs a responsive layout for portrait screens. GDS views only listen while enabled, so the bag view is re-initialised each time the window opens.
- `ItemActionSheet` (equip, details, roll, destroy), `ItemRollUI`, `ItemTooltipText` and `UIStatBar` (HUD vitals).

### Skills (PoE 2 style)
- Gems are not socketed in gear. `SkillLoadoutService` (Zenject singleton) owns the known gems and 6 skill slots: an active gem plus up to 3 linked supports each. Slot 1 is the main attack (`CombatSystem`), the others auto-cast (`AutoCastSystem`) or, for auras, stay up (`AuraSystem`). A run opens 3 slots and one more per act cleared.
- Picking up a gem drop opens a pick-1-of-3 gem offer (`ItemPickupSystem` → `GemOfferService` → `GemPickUI`); the chosen gem is learned and auto-socketed by `SkillLoadoutService.Learn` (actives: first empty slot; supports: first slot whose skill they support, in slot order). Supports are only offered, and only fit, next to a slotted active skill: a slot never holds supports alone (clearing or moving an active drops its supports).
- `PlayerView.GetMainSkillLinks` / `GetLinksFor` / `GetAllSkillAbilities` expose the slots to combat. `SkillsScreen` edits them: PoE style rows of diamond sockets from `GemSlotWidget` (`Resources/UI/GemSlot.prefab`, built by Curve-Dash/UI/Build Gem Slot from the Synty Hotbar03 slot).
- HUD flask bar: Synty HotBar01 cut to 3 slots (`GameHudBuilder.BuildFlaskBar`; rebuild with Curve-Dash/UI/Build Game HUD).

### Passive tree
- Data: `Resources/PassiveTree.asset` (`PassiveTreeData`), built by menu Curve-Dash/Passive Tree/Build Starter Tree (`Editor/PassiveTreeBuilder.cs`, 58 nodes, Warrior/Ranger/Mage starts) and fine-tuned in Curve-Dash/Passive Tree Editor. Node ids are save keys: keep the builder's order stable.
- `PassiveTreeService` (Zenject singleton) owns the class start and allocated nodes (`UserData.PassiveStart` / `PassiveNodes`). Points = level - 1. Edits stay pending until Confirm; refunds and full resets cost gold (`UserData.TotalCoins`) from level 20. Confirmed nodes go to `PlayerCalcService.SetPassives`; flat life/mana/armour/evasion/resistances are mirrored to the legacy character sheet. Keystone `TwoSlotsOnly` caps `SkillLoadoutService.SlotCap` at 2.
- `PassiveTreeScreen` (menu button "Tree") with `PanZoomArea` (drag, pinch, wheel).

### Run boons (roguelike layer)
- `WaveSystem.BossCleared` (mini boss or boss wave cleared) → `RunBoonService` pauses the game and offers 3 boons from `Resources/BoonCatalog.asset` (built by Curve-Dash/Run Boons/Build Starter Boons). Rarity odds per card differ for mini bosses and act bosses; an act boss always offers an Epic.
- Taken boons stack up to `MaxStacks`, go to `PlayerCalcService.SetRunModifiers` (and flat life/defences to the legacy sheet via `LegacySheetBridge`), and clear on `WaveSystem.RunReset`. Not saved.
- `BoonPickUI` is the modal; the character screen lists the run's boons. `ModText` turns modifiers into player-facing text.

### Map modifiers
- `MapModifierService` holds up to 3 modifiers from `Resources/MapModCatalog.asset` (built by Curve-Dash/Map Modifiers/Build Starter Mods), saved in `UserData.MapMods` and locked in on `WaveSystem.RunReset`.
- Monster side: life and speed in `WaveSystem.Spawn`, count in `StartWave`, hit damage in `GameSystem`. Reward side: experience in `ObstacleSystem`, item level and rarity upgrade in `LootOfferService`.
- `MapModsScreen` (menu button "Map").

### Patched third-party code
- `Assets/GDS/Core.UGUI/Views/Grid/GridBagView.cs` `Update` uses `Pointer.current` (the original used `Mouse.current`). Re-importing GDS reverts this.

### Item hierarchy
`ItemData` → `WeaponData` → `BowData` | `OneHandedWeaponData` | `TwoHandedWeaponData` | `OffHandData`
Also: `ArmorItemData`, `GemItemData`, `CurrencyItemData`, `FlaskItemData`, `BeltItemData`.

## UI rules

Read **`../Docs/UI_GUIDE.md`** before building or changing any player-facing UI: type scale, spacing, colour and rarity sources, 88-unit touch targets, which Synty sprites to use, and portrait/landscape layout. Check changes with Curve-Dash/UI/Capture All Screens (both orientations); open problems are tracked in `../Docs/UI_Issues.md`.

## World Art (KUBIKOS)

- Block-part skins, obstacles and clouds in `GameAssetCatalog` point to wrapper prefabs in `Assets/Prefabs/Kubikos/` (Tiles, Obstacles, Clouds). Each wrapper scales and positions a Kubikos URP prefab to match the footprint of the VoxBox asset it replaced. The wrappers are addressable.
- Pickup prefabs in `Assets/Prefabs/Pickups/` (Gem/Curency/Flask defaults, Crystal, Shield) keep their GUIDs but now use a Kubikos "Model" child, and the old renderer is disabled.
- `Assets/Materials/TerrainMat.mat` uses Kubikos `Textures/Planes/Ground.png`.
- `Assets/Art/UI/Legacy/` holds generic sprites, the fade animator, the audio mixer and the avatar render texture salvaged from Devion (same GUIDs) that MainGame still uses.

## Data & Persistence

- `DataManager` — JSON-serializes `UserData` to PlayerPrefs
- `UserData` — coins, equipped character, equipment dictionary, shop unlocks, cloud sync timestamp
- `CloudSaveManager` — Unity Cloud Save integration

## Game State Flow

`GameStateComponent.State` enum: `Title → Playing → GameOver → GameEnd`

Gameplay loop: player moves (input → `PlayerComponent.Direction`) → camera/terrain follow → monsters spawn ahead every 2.5s at ~40m → collision events → combat (attack timer + cooldown) → loot drops → equipment updates trigger stat recalc.

## Key Directories

```
Assets/Scripts/
  Components/         ECS data components
  Systems/            ECS systems (Equipment/ subfolder for equipment logic)
  Views/              MonoBehaviour view layer
  Services/           Business logic (ShopService, SmartEquipService, etc.)
  Settings/           ScriptableObject catalogs & GameSettings
  ScriptableObjects/  ItemData, WeaponData, MonsterData, ability definitions
  Models/             UserData, WeaponInstance, ItemStat, StatModifier
  UI/                 UI controllers & elements
  Managers/           DataManager, CloudSaveManager, VfxPoolManager
  Editor/             Editor tools and editor-mode tests
  Test/               Runtime tests
Assets/Scenes/
  MainGame.unity      Primary gameplay scene
  TestScene.unity
```

## Core Dependencies

| Package | Purpose |
|---------|---------|
| `com.leopotam.ecslite` | ECS framework |
| `com.svermeulen.extenject` | Zenject DI |
| `com.unity.addressables` | Asset loading |
| `com.unity.inputsystem` | Input |
| `com.unity.services.cloudsave` | Cloud persistence |
| `com.unity.render-pipelines.universal` | URP |
| GDS Inventory Framework PRO | Inventory grid / equipment UI (third-party, `Assets/GDS/`) |
| KUBIKOS 3D Cube World | World art: tiles, trees, clouds, pickups |

## Development Notes

- **No build CLI** — open the project in Unity Editor (6000.5.8f1) and use the Unity Editor build pipeline.
- **Tests** live in `Assets/Scripts/Editor/` (edit-mode) and `Assets/Scripts/Test/` (play-mode). Run via Unity Test Runner (`Window > General > Test Runner`).
- Equipment data assets live in `Assets/Data/DTOS/Weapons/` as ScriptableObject `.asset` files; edit them in the Inspector or with custom editor tools in `Assets/Scripts/Editor/`.
- `com.leopotam.ecslite.unityeditor` is **embedded** in `Packages/` (not pulled from git) because upstream uses `EndNameEditAction`, an error in Unity 6000.5. To go back to upstream, delete the folder and re-add the git URL to `manifest.json`.
- Unity 6000.5 makes the int instance-ID APIs (`GetInstanceID`, `InstanceIDToObject`, `EndNameEditAction`) compile errors — use `GetEntityId()` / `EditorUtility.EntityIdToObject` / `AssetCreationEndAction`. 
- URP 17.5 removed the compatibility-mode `ScriptableRenderPass.Execute` / `OnCameraSetup`; render features must implement `RecordRenderGraph` only.
- VFX and monster GameObjects use Zenject pools (`VfxPoolManager`) — do not Destroy them directly; return them to the pool.
