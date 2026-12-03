# Phase 1: Đặc tả bộ tính chỉ số và dữ liệu (học kiến trúc từ PoB)

> Đầu vào: mã nguồn Path of Building (`D:\UNITY_PROJECTS\Curve-Dash-Reference\ThirdPerson\PathOfBuilding\src`) và code hiện tại của game.
> Đầu ra: thiết kế C# **của riêng game**, dùng ở Phase 2+. Chỉ học **cấu trúc và cơ chế**. Không đưa dữ liệu, tên gọi hay hằng số của PoE vào game (xem [GDD](GDD_IdleARPG.md)).

---

## 1. PoB làm thế nào (những gì đáng học)

| Khái niệm | Ở đâu trong PoB | Ý chính |
|---|---|---|
| **Modifier** | `Modules/ModTools.lua` → `modLib.createMod` | `{ name, type, value, flags, keywordFlags, source, [tags…] }`. `type` ∈ `BASE / INC / MORE / FLAG / OVERRIDE / LIST` |
| **ModDB** | `Classes/ModDB.lua`, `Classes/ModStore.lua` | Mod gom theo `name`, có **chuỗi cha** (skill → player). Truy vấn `Sum(type)`, `More()`, `Flag()`, `Override()` |
| **Khớp phạm vi** | `ModDB.lua:144` | Mod áp dụng khi `(queryFlags & mod.flags) == mod.flags` (query phải có **đủ** flag của mod) **và** keyword khớp **bất kỳ** (hoặc tất cả nếu có `MatchAll`) |
| **Flag** | `Data/Global.lua:103–172` | `ModFlag`: chế độ (Attack/Spell/Hit/Dot), nguồn (Melee/Area/Projectile), loại vũ khí. `KeywordFlag`: nguyên tố, Aura, Movement, Minion, Ailment… |
| **More** | `ModDB.lua:164` | Mỗi mod MORE nhân riêng: `Π(1 + v/100)`. INC thì **cộng dồn**: `1 + ΣINC/100` |
| **Điều kiện** | `ModStore.lua:359+ EvalMod` | Tag trên mod: `Condition`, `Multiplier` (mỗi X), `PerStat`, `StatThreshold`, `SkillType`, `ActorCondition`… Đánh giá lúc truy vấn |
| **Damage** | `Modules/CalcOffence.lua:70 calcDamage` | Chuỗi chuyển đổi `Physical → Lightning → Cold → Fire → Chaos` (chỉ chuyển về phía sau). Mỗi loại: `(base + chuyển đổi) × (1+ΣINC) × ΠMORE` |
| **Tốc độ, chí mạng, trúng** | `CalcOffence.lua:2276–2466, 3077+` | `Speed = 1/time × inc × more`, bị giới hạn bởi cooldown. Crit chance có trần, crit multi. HitChance theo accuracy và block |
| **Phòng thủ** | `Modules/CalcDefence.lua:69 armourReductionF` | Giảm sát thương vật lý `A / (A + k·raw)`. Kháng có trần và trần tối đa. EHP = số đòn chịu được × sát thương đòn |
| **Item base** | `Data/Bases/*.lua` | Base có `type`, `tags`, `implicit`, `weapon{PhysMin, PhysMax, Crit, AttackRate, Range}`, `req` |
| **Affix** | `Data/ModExplicit.lua` | `{ type=Prefix/Suffix, level, group, weightKey/weightVal theo tag, modTags }`, mỗi tier là một dòng |
| **Skill gem** | `Data/Skills/act_*.lua` | `skillTypes` (tag), `baseFlags`, `castTime`, `levels[n] = {min, max, critChance, damageEffectiveness, cost}`, `qualityStats` |
| **Support gem** | `Data/Skills/sup_*.lua` | `requireSkillTypes`, `excludeSkillTypes`, `addSkillTypes`, `manaMultiplier`, `levels` |
| **Cây passive** | `TreeData/*/tree.lua` | Node: `group/orbit/orbitIndex` (vị trí), `in/out` (cạnh), `isNotable/isKeystone/isJewelSocket`, `stats` dạng **text** |

### Không học theo
- **`ModParser.lua` (7176 dòng)**: PoB phải phân tích chữ ("60% increased Damage…") thành mod vì dữ liệu gốc là text. Game ta **lưu mod có cấu trúc ngay từ đầu**, rồi sinh chữ hiển thị từ mod. Bỏ hoàn toàn bước phân tích text.
- Influence, trade, corruption, timeless jewel, minion, totem, trap, mine, PvP: ngoài phạm vi.
- Mọi bảng số và tên của GGG.

---

## 2. Thiết kế lõi cho game

Đặt trong `Assets/Scripts/Stats/`, có **asmdef riêng `STG.CurveDash.Stats`**: C# thuần, không phụ thuộc ECS/Zenject, để test nhanh bằng EditMode. Code game (Assembly-CSharp) tham chiếu vào.

### 2.1 StatId
```csharp
public enum StatId : ushort   // chỉ THÊM vào cuối, không đổi thứ tự (asset lưu theo số)
{
    // Pools
    Life, Mana, EnergyShield, LifeRegen, ManaRegen, LifeOnKill, ManaOnKill,
    // Attributes
    Strength, Dexterity, Intelligence,
    // Damage
    Damage, PhysicalDamage, FireDamage, ColdDamage, LightningDamage, ChaosDamage, ElementalDamage,
    PhysicalMin, PhysicalMax, FireMin, FireMax, ColdMin, ColdMax, LightningMin, LightningMax, ChaosMin, ChaosMax,
    PhysicalToFire, PhysicalToCold, PhysicalToLightning, ColdToFire, LightningToCold, /* … */
    // Speed / crit / accuracy
    AttackSpeed, CastSpeed, CritChance, CritMultiplier, Accuracy,
    // Skill shape
    AreaOfEffect, ProjectileCount, ProjectileSpeed, Duration, CooldownRecovery, ManaCost,
    // Defence
    Armour, Evasion, BlockChance, FireResist, ColdResist, LightningResist, ChaosResist,
    FireResistMax, ColdResistMax, LightningResistMax, DamageTaken,
    // Movement / AI
    MovementSpeed, Reflex,
    // Loot / meta
    ItemQuantity, ItemRarity, GoldFind, ExperienceGain,
    // Ailments (giai đoạn sau)
    IgniteChance, FreezeChance, ShockChance, BleedChance, PoisonChance,
}
```

### 2.2 Modifier
```csharp
public enum ModOp : byte { Base, Inc, More, Flag, Override }

[Flags] public enum ModScope : uint   // ~ ModFlag của PoB: query phải có ĐỦ các bit
{
    None = 0, Attack = 1<<0, Spell = 1<<1, Hit = 1<<2, Dot = 1<<3,
    Melee = 1<<8, Area = 1<<9, Projectile = 1<<10, Ailment = 1<<11,
    Sword = 1<<16, Axe = 1<<17, Bow = 1<<18, Staff = 1<<19, Wand = 1<<20, Dagger = 1<<21, Mace = 1<<22,
    OneHand = 1<<28, TwoHand = 1<<29,
}

[Flags] public enum SkillTag : uint   // ~ KeywordFlag + SkillType: khớp BẤT KỲ bit nào (trừ khi MatchAll)
{
    None = 0, Attack = 1<<0, Spell = 1<<1, Melee = 1<<2, Projectile = 1<<3, Area = 1<<4, Duration = 1<<5,
    Physical = 1<<6, Fire = 1<<7, Cold = 1<<8, Lightning = 1<<9, Chaos = 1<<10,
    Aura = 1<<11, Buff = 1<<12, Movement = 1<<13, Guard = 1<<14, Trigger = 1<<15, Ultimate = 1<<16,
    MatchAll = 1u<<31,
}

[Serializable] public struct Modifier
{
    public StatId Stat; public ModOp Op; public float Value;
    public ModScope Scope;          // None = toàn cục
    public SkillTag Tags;           // None = mọi skill
    public ModCondition[] Conditions; // null = luôn áp dụng
    [NonSerialized] public object Source; // item, node, gem, buff… để gỡ theo nhóm
}
```

### 2.3 Điều kiện (tập con của tag PoB)
```csharp
public enum ConditionKind : byte { Flag, PerAmount, StatAtLeast, StatBelowPercent }
[Serializable] public struct ModCondition
{
    public ConditionKind Kind;
    public ActorFlag Flag;    // LowLife, FullLife, KilledRecently, CritRecently, Moving, EnemyIgnited, EnemyIsBoss…
    public StatId Stat;       // với PerAmount/StatAtLeast: "mỗi 10 Strength", "khi có ≥ 200 Armour"
    public float Amount;
}
```
`ActorState` (bitset flag + một vài bộ đếm) do runtime cập nhật. Truy vấn đọc trạng thái này qua `CalcContext`.

### 2.4 ModDB
```csharp
public sealed class ModDB
{
    public ModDB Parent;                                   // skill DB → player DB
    readonly Dictionary<StatId, List<Modifier>> _mods;
    public void Add(in Modifier m); public void AddRange(IEnumerable<Modifier> ms);
    public int RemoveBySource(object source);

    public float Sum(ModOp op, in CalcQuery q, params StatId[] stats);   // Base / Inc
    public float More(in CalcQuery q, params StatId[] stats);            // Π(1 + v/100)
    public bool  Flag(in CalcQuery q, StatId stat);
    public float? Override(in CalcQuery q, StatId stat);
    public float Calc(in CalcQuery q, params StatId[] stats)             // (ΣBase) × (1+ΣInc/100) × More
}
public readonly struct CalcQuery { public readonly ModScope Scope; public readonly SkillTag Tags; public readonly ActorState Actor; }
```
- **Luật khớp:** `(q.Scope & m.Scope) == m.Scope` **và** (`m.Tags == None` hoặc `(q.Tags & m.Tags) != 0`, hoặc khớp đủ khi có `MatchAll`) **và** mọi điều kiện đều đúng.
- Truy vấn nhiều stat cùng lúc, ví dụ `Calc(q, Damage, FireDamage, ElementalDamage)`, đúng như PoB gom `damageStatsForTypes`.
- **Không làm tròn** từng mod MORE như PoB. Chỉ làm tròn khi hiển thị.

### 2.5 Quy trình tính (CalcEngine)

**Không tính mỗi frame.** Chỉ dựng lại `CalcEnv` khi có thay đổi (đổi đồ, đổi node cây, đổi gem, nhận hoặc mất buff run), rồi cache kết quả.

```
BuildEnv: player ModDB = base theo level + thuộc tính + item (implicit + affix) + node cây + Ngọc + buff run + meta
          mỗi slot skill: skill ModDB (parent = player) = gem level/quality + support + "tag cộng thêm" của support
CalcDefence(player)      → DefenceOutput
CalcOffence(skill) × N   → SkillOutput
```

**Offence (mỗi skill):**
1. **Base:** Attack thì lấy damage vũ khí (hoặc tay không). Spell thì lấy bảng level của gem. Damage cộng phẳng × `DamageEffectiveness` của gem.
2. **Chuyển đổi:** theo thứ tự `Physical → Lightning → Cold → Fire → Chaos`, mỗi loại chỉ chuyển sang loại phía sau, tổng ≤ 100% (vượt thì chia lại theo tỉ lệ).
3. **Mỗi loại damage:** `(base + phần chuyển sang) × (1 + ΣInc/100) × ΠMore`. Query gồm Scope và Tags của skill **cộng tag nguyên tố của loại đó** (damage lửa chuyển từ vật lý ăn cả mod vật lý lẫn mod lửa, như PoB).
4. **Crit:** `chance = clamp(base × (1+inc), 0, CritCap)`, `multi = 150% + Σ`. `CritEffect = 1 + chance × (multi − 1)`.
5. **Trúng:** spell luôn trúng. Attack theo hàm accuracy và evasion của quái (hằng số tự đặt).
6. **Tốc độ:** `1/castTime × (1+inc) × more`, giới hạn bởi cooldown nếu có.
7. **Giảm trừ của quái:** kháng của quái (theo hồ sơ Act/bậc) trừ xuyên kháng. Vật lý qua giáp quái `A/(A + k·raw)`.
8. **Kết quả:** `AvgHit`, `HitDps = AvgHit × CritEffect × HitChance × Speed`, cùng `ManaCostPerSec`, `Range`, `AreaRadius`, `ProjectileCount`. Riêng ước lượng "trúng bao nhiêu quái" là **giả định cấu hình** theo tag (AoE trúng khoảng 3, projectile trúng 1 cộng số xuyên…), chỉ dùng cho so sánh và mô phỏng.

**Defence:**
- `Life/Mana/ES = (base + theo level + từ thuộc tính + ΣBase) × (1+ΣInc) × More`.
- Kháng: `min(Σ, ResistMax)` với ResistMax mặc định 75 (tự chỉnh), có trừ phạt theo bậc độ khó.
- Giáp: `A / (A + k × raw)`, với `k` tự chỉnh, khởi điểm khoảng 5. Né: `E / (E + c × accQuái)`, kẹp trong một khoảng.
- **EHP** tính theo **hồ sơ sát thương của Act hiện tại** (ví dụ Act 2 là 60% vật lý, 40% lửa): `pool / (1 − giảm trừ có trọng số)`.

### 2.6 Ai dùng kết quả
| Nơi dùng | Lấy gì |
|---|---|
| Combat runtime (ECS) | `SkillOutput` đã cache: damage roll, tốc độ, crit, chi phí mana, tầm |
| So sánh item trong hộp mù | Dựng env tạm với item ứng viên → hiển thị chênh lệch `HitDps` và `EHP` |
| Xem trước cây kỹ năng | Env tạm với node mới → hiển thị chênh lệch |
| Gợi ý khi thua boss | `HitDps` so với `RecommendedDps[Act, tier]` |
| Mô phỏng cân bằng | Chạy headless trong EditMode test hoặc script → xuất CSV |

---

## 3. Định dạng dữ liệu

### 3.1 Item
```csharp
class ItemBaseData : ScriptableObject {        // ~ Data/Bases của PoB, nội dung tự đặt
    string Id; EquipSlot Slot; ItemTag[] Tags; int DropLevel;
    Modifier[] Implicits;
    WeaponStats Weapon;   // PhysMin, PhysMax, CritChance, AttacksPerSecond, Range, ModScope (Sword|OneHand|…)
    DefenceStats Defence; // Armour, Evasion, EnergyShield, Block
}
class AffixData : ScriptableObject {           // ĐÃ CÓ: giữ tiers/weight/group/ilvl/AllowedTags
    // ĐỔI: StatType Stat + ExtraStats  →  mỗi tier có ModTemplate[] (StatId, Op, Scope, Tags, Min, Max)
}
[Serializable] class ItemInstance {            // dữ liệu lưu save
    string BaseId; int ItemLevel; Rarity Rarity; int Quality;
    List<RolledAffix> Affixes;                 // AffixId, TierIndex, float[] RolledValues
    string UniqueId;                           // null nếu không phải Unique
}
```

### 3.2 Skill gem (gắn với auto-cast)
```csharp
class SkillGemData : ScriptableObject {
    string Id; SkillTag Tags; ModScope Scope; bool UsesWeapon;
    float CastTime; float Cooldown;
    GemLevel[] Levels;          // DamageMin/Max theo loại, DamageEffectiveness, CritChance, ManaCost, Modifier[] Extra
    ModTemplate[] QualityMods;  // theo mỗi 1% quality
    AutoCastPreset DefaultPreset;  // điều kiện và mục tiêu mặc định theo tag (GDD §3)
    SkillExecutor Executor;     // prefab hoặc behaviour thực thi: projectile, AoE, melee, aura…
}
class SupportGemData : ScriptableObject {
    string Id; SkillTag RequireAny; SkillTag Exclude; SkillTag AddTags;
    float ManaMultiplier; GemLevel[] Levels;   // Modifier[] mỗi level, có thể có scope
    TriggerDef Trigger;         // None | OnCrit | OnHitTaken | OnKill | Periodic(seconds)
}
```

### 3.3 Cây kỹ năng
```csharp
class PassiveTreeData : ScriptableObject {
    PassiveNode[] Nodes; Edge[] Edges;          // cạnh vô hướng
    int[] StartNodes;                           // Warrior / Ranger / Mage
}
[Serializable] class PassiveNode {
    int Id; string Name; NodeType Type;         // Small, Notable, Keystone, JewelSocket, Start
    Vector2 Position; string IconId;
    Modifier[] Mods;                            // có cấu trúc, KHÔNG phải text như PoB
    KeystoneRule Rule;                          // keystone đổi luật auto-cast (GDD §5)
}
```
- **Hợp lệ:** mọi node đã chọn phải nối được về điểm xuất phát (BFS). Khi bỏ một node, kiểm tra các node còn lại vẫn liền mạch.
- **Tự tìm đường:** BFS từ tập node đã chọn tới node đích. Số điểm cần bằng độ dài đường.
- Lưu save: `int[] AllocatedNodeIds`, `int StartNodeId`.

### 3.4 Chữ hiển thị
Bảng `StatDescription`: `(StatId, Op, Scope, Tags)` → mẫu tiếng Anh, ví dụ `"{0}% increased {scope} Fire Damage"`, `"{0}% more Damage"`, `"+{0} to maximum Life"`. Dùng chung cho tooltip item, node cây và gem. Đây là thay thế gọn cho `StatDescriber.lua` và `ModParser` của PoB.

---

## 4. Chuyển từ code hiện tại

| Hiện tại | Hướng đi |
|---|---|
| `CharacterStats/` (`Stat`, `Attribute`, `StatMod` Flat/PercentAdd/PercentMult theo **tên chuỗi**) | Thay việc tính bằng `ModDB` + `CalcEngine`. **Giữ** `Attribute` cho giá trị hiện tại của Life/Mana khi chạy (máu đang còn), max lấy từ `DefenceOutput` |
| `Models/ItemStat.cs` `StatType` (25 giá trị) + `StatModifier` | Chuyển sang `StatId` + `Modifier`. Viết **script editor migrate** ánh xạ `StatType` → `(StatId, Op, Scope)` cho mọi asset affix |
| `AffixData` (tiers, weight, group, ilvl, tag) | **Giữ khung**. Đổi phần stat thành `ModTemplate[]` |
| `AffixRoller`, `ItemRollService` | Giữ. Đầu ra đổi thành `RolledAffix` |
| `AffixStatMapper`, `StatPowerTable` | Mapper thành "item → Modifier[]". StatPowerTable thay bằng chênh lệch tính thật (giữ làm dự phòng heuristic nếu cần) |
| `PoEAbility`, `SupportAbilityData` (`SupportStat`, `SupportForm.More`) | Thành `SkillGemData` và `SupportGemData`. Logic `Execute` tách sang `SkillExecutor`. **Đổi tên lớp** bỏ chữ "PoE" |
| `CombatSystem` (833 dòng, tự tính damage) | Đọc `SkillOutput` đã cache. Chỉ còn roll trong khoảng min–max, crit và áp lên quái |
| `PlayerStatService` | Thành nơi giữ `CalcEnv` và phát sự kiện "chỉ số đổi" cho UI và runtime |

**⚠️ Nội dung cần đổi tên trước khi ra mắt:** các asset trong `Assets/Data/DTOS/Abilities/` đang dùng tên skill của PoE (Flicker Strike, Cyclone, Heavy Strike, Ice Shot, Split Arrow, Tornado Shot, Freezing Pulse, Arc). Cần đặt tên và thiết kế lại theo bộ skill riêng. "Fireball" là tên chung nên giữ được.

---

## 5. Kiểm thử
EditMode test trong `STG.CurveDash.Stats.Tests`:
- Toán: Inc cộng dồn, More nhân riêng, Override, Flag.
- Khớp phạm vi: mod `Spell|Area` không ăn vào query `Spell`. Mod tag `Fire` ăn vào skill `Fire|Projectile`. `MatchAll`.
- Điều kiện: `LowLife`, "mỗi 10 Strength".
- Chuyển đổi: 50% vật lý sang lửa thì phần lửa ăn cả mod vật lý lẫn mod lửa. Tổng vượt 100% thì chia lại.
- Crit, tốc độ, giới hạn cooldown, trần kháng, công thức giáp.
- **Snapshot:** 3 build mẫu (Warrior, Ranger, Mage) với đồ cố định cho ra DPS/EHP cố định, để phát hiện khi công thức bị đổi ngoài ý muốn.

---

## 6. Thứ tự làm ở Phase 2
1. `Stats` core: `StatId`, `Modifier`, `ModDB`, điều kiện, kèm test.
2. `CalcEngine` tối thiểu: hit, chuyển đổi, crit, tốc độ, kháng, giáp, EHP, kèm test.
3. `ItemBaseData`, `SkillGemData`, `SupportGemData` dạng có cấu trúc, script migrate affix và ability cũ.
4. Nối vào game: trang bị → ModDB, `CombatSystem` đọc `SkillOutput`, bảng chỉ số nhân vật.
5. Chênh lệch DPS/EHP khi so sánh item (chuẩn bị cho hộp mù ở Phase 3).
6. `PassiveTreeData` và editor (Phase 4).

---

## 7. Đã chốt (2026-12-02)
1. **Thuộc tính Str/Dex/Int:** game đang có sẵn. **Giữ, chỉ cho bonus** (Str: +Life và +damage cận chiến, Dex: +Accuracy và +Evasion, Int: +Mana và +ES), **không có yêu cầu thuộc tính cứng để mặc đồ**, vì yêu cầu cứng dễ gây khó chịu trên game idle điện thoại. Yêu cầu chỉ còn theo **level**.
2. **Loại damage:** **5 loại** (Vật lý, Lửa, Băng, Sét, Hỗn mang) cùng chuỗi chuyển đổi.
3. **Hiệu ứng (ailment) lúc ra mắt:** **Cháy, Làm lạnh/Đóng băng, Sốc, Chảy máu, Độc** ở dạng đơn giản, làm từ Phase 3–5. Phase 2 chỉ có damage hit.
