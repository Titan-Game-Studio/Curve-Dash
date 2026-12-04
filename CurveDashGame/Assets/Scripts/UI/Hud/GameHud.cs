using STG.CurveDash.Inventory;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// In-game HUD built from the Synty Fantasy Warrior HUD pack (prefab <c>Resources/UI/GameHud</c>, assembled by
    /// the editor menu Curve-Dash/UI/Build Game HUD). Binds:
    /// <list type="bullet">
    /// <item>ARPG bar: life / mana vials, XP bar and the skill bar (main attack + auto-cast slots with cooldowns).</item>
    /// <item>Objectives panel: act, wave and monsters left.</item>
    /// <item>Boss bar while a mini boss or boss is alive.</item>
    /// <item>Wave / act banner and the level-up popup.</item>
    /// </list>
    /// Self-instantiating; visible only while the game is being played.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        public const string ResourcePath = "UI/GameHud";

        const float BannerTime = 2.2f;
        const float ActBannerTime = 3.5f;
        const float LevelUpTime = 2.5f;
        const float FadeTime = 0.35f;

        static readonly Color BossRed = new Color(0.85f, 0.15f, 0.12f, 1f);
        static readonly Color MiniBossOrange = new Color(0.95f, 0.55f, 0.12f, 1f);

        /// <summary>True when the HUD prefab exists, so the old self-bootstrapped HUD pieces stay off.</summary>
        public static bool Available => Resources.Load<GameObject>(ResourcePath) != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<GameHud>() != null) return;
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "[GameHUD]";
            DontDestroyOnLoad(go);
            if (go.GetComponent<GameHud>() == null) go.AddComponent<GameHud>();
        }

        sealed class SkillItem
        {
            public GameObject Root;
            public Image Icon;
            public GameObject Cooldown;
            public Image CooldownFill;
            public TMP_Text CooldownLabel;
            public GameObject Input;
            public TMP_Text InputLabel;
            public AbilityData Ability;
            public string Tag;
        }

        // ------------------------------------------------------------------ bound widgets
        GameObject _content;
        Slider _life, _mana, _xp;
        TMP_Text _lifeLabel, _manaLabel, _xpLabel;
        readonly List<SkillItem> _items = new List<SkillItem>();
        readonly List<SkillItem> _flasks = new List<SkillItem>();
        TMP_Text _badgeLevel;
        Slider _badgeXp;
        PlayerInventoryService _inventory;
        BeltFlaskService _flaskService;

        GameObject _objectives;
        TMP_Text _objHeader;
        readonly List<GameObject> _objRows = new List<GameObject>();
        readonly List<TMP_Text> _objTexts = new List<TMP_Text>();

        GameObject _bossRoot;
        Slider _bossSlider;
        Image _bossFill;
        TMP_Text _bossName, _bossHp;

        GameObject _banner;
        CanvasGroup _bannerGroup;
        TMP_Text _bannerTitle, _bannerSub;
        float _bannerTimer;

        GameObject _title, _gameOver;
        TMP_Text _titleInfo, _gameOverSummary;
        GameState _shownState = (GameState)(-1);

        GameObject _levelUp;
        TMP_Text _levelUpLevel;
        float _levelUpTimer;
        int _lastLevel = -1;

        // ------------------------------------------------------------------ data sources
        GameStateService _gameState;
        PlayerStatService _stats;
        PlayerView _player;
        WaveSystem _waves;
        bool _skillsDirty = true;

        Canvas _canvas;

        void Awake()
        {
            _canvas = GetComponent<Canvas>();
            _content = transform.Find("Content")?.gameObject ?? gameObject;
            var root = _content.transform;

            var bar = root.Find("ARPGBar");
            if (bar != null)
            {
                _life = Find<Slider>(bar, "Container_Left/HUD_Container/Slider_Vertical");
                _mana = Find<Slider>(bar, "Container_Right/HUD_Container/Slider_Vertical");
                _lifeLabel = Find<TMP_Text>(bar, "Container_Left/HUD_Container/Label_Value");
                _manaLabel = Find<TMP_Text>(bar, "Container_Right/HUD_Container/Label_Value");
                _xp = bar.Find("XPBar")?.GetComponentInChildren<Slider>(true);
                _xpLabel = Find<TMP_Text>(bar, "XPBar/Label_XP");
                var actionBar = bar.Find("ActionBar");
                if (actionBar != null)
                    foreach (Transform item in actionBar) _items.Add(BindItem(item));
            }
            foreach (var s in new[] { _life, _mana, _xp }) PrepareSlider(s);

            var flaskBar = root.Find("FlaskBar/ActionBar");
            if (flaskBar != null)
            {
                foreach (Transform item in flaskBar)
                    if (item.name.StartsWith("Flask_")) _flasks.Add(BindFlask(item));
                _badgeLevel = Find<TMP_Text>(flaskBar, "HUD_PlayerLevel/Content/Label_PlayerLevel");
                _badgeXp = flaskBar.Find("HUD_PlayerLevel/Content/Background/Slider_Vertical")?.GetComponent<Slider>();
                PrepareSlider(_badgeXp);
                var badgeAnim = flaskBar.Find("HUD_PlayerLevel")?.GetComponent<Animator>();
                if (badgeAnim != null) badgeAnim.enabled = false;
            }

            _objectives = root.Find("Objectives")?.gameObject;
            if (_objectives != null)
            {
                _objHeader = Find<TMP_Text>(_objectives.transform, "Content/HUD_Objective_Header/Content/Text/Label_Location");
                var list = _objectives.transform.Find("Content/Objective_List");
                if (list != null)
                    foreach (Transform row in list)
                    {
                        var text = row.Find("Content/Text")?.GetComponentInChildren<TMP_Text>(true);
                        if (text == null) continue;
                        _objRows.Add(row.gameObject);
                        _objTexts.Add(text);
                    }
            }

            _bossRoot = root.Find("BossBar")?.gameObject;
            if (_bossRoot != null)
            {
                _bossSlider = _bossRoot.GetComponentInChildren<Slider>(true);
                _bossFill = _bossSlider != null && _bossSlider.fillRect != null ? _bossSlider.fillRect.GetComponent<Image>() : null;
                _bossName = FindDeep<TMP_Text>(_bossRoot.transform, "Label_BossName");
                _bossHp = FindDeep<TMP_Text>(_bossRoot.transform, "Label_HP");
                PrepareSlider(_bossSlider);
                _bossRoot.SetActive(false);
            }

            _banner = root.Find("Banner")?.gameObject;
            if (_banner != null)
            {
                _bannerGroup = _banner.GetComponent<CanvasGroup>() ?? _banner.AddComponent<CanvasGroup>();
                _bannerTitle = FindDeep<TMP_Text>(_banner.transform, "Label_Location");
                _bannerSub = FindDeep<TMP_Text>(_banner.transform, "Label_Region");
                _banner.SetActive(false);
            }

            _levelUp = root.Find("LevelUp")?.gameObject;
            if (_levelUp != null)
            {
                _levelUpLevel = FindDeep<TMP_Text>(_levelUp.transform, "Label_PlayerLevel");
                _levelUp.SetActive(false);
            }

            // The Synty parts are placed at 0.4-0.7 scale: lift their small labels to the guide's minimum (§2).
            ReadableSize(_lifeLabel, 22f);
            ReadableSize(_manaLabel, 22f);
            ReadableSize(_xpLabel, 20f);
            foreach (var s in _items) ReadableSize(s.InputLabel, 18f);
            foreach (var s in _flasks) ReadableSize(s.InputLabel, 20f);
            foreach (var t in _objTexts) ReadableSize(t, 22f);

            _content.SetActive(false);

            _title = transform.Find("Title")?.gameObject;
            if (_title != null)
            {
                _titleInfo = FindDeep<TMP_Text>(_title.transform, "Label_Info");
                _title.SetActive(false);
            }
            _gameOver = transform.Find("GameOver")?.gameObject;
            if (_gameOver != null)
            {
                _gameOverSummary = FindDeep<TMP_Text>(_gameOver.transform, "Label_Summary");
                _gameOver.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (_player != null) _player.SocketedSkillsChanged -= MarkSkillsDirty;
            BindWaves(null);
        }

        void MarkSkillsDirty() => _skillsDirty = true;

        void LateUpdate()
        {
            ResolveServices();

            if (_gameState == null || !_gameState.HasState) return;
            var state = _gameState.Current;
            if (state != _shownState) EnterState(state);
            if (state != GameState.Playing) return;

            UpdateVitalsAndXp();
            UpdateSkills();
            UpdateFlasks();
            UpdateWaves();
            UpdateTimers();
        }

        // ------------------------------------------------------------------ screens

        /// <summary>
        /// Title and results screens. Both stay non-interactive: GameSystem starts a run on any tap that is not on
        /// a button, so the screens only tell the player to tap.
        /// </summary>
        void EnterState(GameState state)
        {
            _shownState = state;
            bool playing = state == GameState.Playing;
            bool title = state == GameState.Title;
            bool results = state == GameState.GameEnd;

            if (_content.activeSelf != playing) _content.SetActive(playing);
            if (_title != null && _title.activeSelf != title)
            {
                if (title && _titleInfo != null) _titleInfo.text = TitleInfo();
                _title.SetActive(title);
            }
            if (_gameOver != null && _gameOver.activeSelf != results)
            {
                if (results && _gameOverSummary != null) _gameOverSummary.text = RunSummary();
                _gameOver.SetActive(results);
            }
        }

        string TitleInfo()
        {
            return TryLevel(out int level, out _) ? $"Character level {level}" : "";
        }

        string RunSummary()
        {
            var sb = new System.Text.StringBuilder();
            if (_waves != null && _waves.Wave > 0)
            {
                string act = _waves.Loop > 0 ? $"{_waves.Act.DisplayName} +{_waves.Loop}" : _waves.Act.DisplayName;
                sb.AppendLine($"{act}  ·  Wave {_waves.Wave}/{_waves.WaveCount}");
                sb.AppendLine($"Monster level {_waves.MonsterLevel}");
            }
            if (TryLevel(out int level, out int score))
            {
                sb.AppendLine($"Character level {level}");
                sb.Append($"Score {score}");
            }
            return sb.ToString();
        }

        bool TryLevel(out int level, out int score)
        {
            level = score = 0;
            if (_stats == null) return false;
            try
            {
                ref var stat = ref _stats.GetPlayerStat();
                level = stat.Level;
                score = stat.Score;
                return true;
            }
            catch (System.Exception) { return false; }
        }

        void ResolveServices()
        {
            var c = GameInstaller.GlobalContainer;
            if (_gameState == null && c != null) _gameState = c.TryResolve<GameStateService>();
            if (_stats == null && c != null) _stats = c.TryResolve<PlayerStatService>();
            if (_inventory == null && c != null) _inventory = c.TryResolve<PlayerInventoryService>();
            if (_flaskService == null && c != null) _flaskService = c.TryResolve<BeltFlaskService>();
            BindWaves(WaveSystem.Current);

            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerView>();
                if (_player != null)
                {
                    _player.SocketedSkillsChanged += MarkSkillsDirty;
                    _skillsDirty = true;
                }
            }
        }

        // ------------------------------------------------------------------ vitals + xp

        void UpdateVitalsAndXp()
        {
            var sheet = Stats.StatsManager.Player;
            var life = sheet?.GetAttribute(Stats.CharacterStatDefinitions.Life);
            var mana = sheet?.GetAttribute(Stats.CharacterStatDefinitions.Mana);
            var es = sheet?.GetAttribute(Stats.CharacterStatDefinitions.EnergyShield);

            if (life != null)
            {
                SetFraction(_life, life.CurrentValue, life.Value);
                if (_lifeLabel != null)
                {
                    string text = $"{Mathf.CeilToInt(life.CurrentValue)}/{Mathf.CeilToInt(life.Value)}";
                    if (es != null && es.Value > 0f) text += $"\n<color=#8fd3ff>ES {Mathf.CeilToInt(es.CurrentValue)}</color>";
                    _lifeLabel.text = text;
                }
            }
            if (mana != null)
            {
                SetFraction(_mana, mana.CurrentValue, mana.Value);
                if (_manaLabel != null) _manaLabel.text = $"{Mathf.CeilToInt(mana.CurrentValue)}/{Mathf.CeilToInt(mana.Value)}";
            }

            if (_stats == null) return;
            int level, exp;
            try
            {
                ref var stat = ref _stats.GetPlayerStat();
                level = stat.Level;
                exp = stat.Exp;
            }
            catch (System.Exception) { return; } // no player entity yet

            int need = PlayerStatService.ExpToNextLevel(level);
            SetFraction(_xp, exp, need);
            SetFraction(_badgeXp, exp, need);
            if (_badgeLevel != null) _badgeLevel.text = level.ToString();
            if (_xpLabel != null) _xpLabel.text = $"Lv {level}  ·  {exp}/{need}";

            if (_lastLevel >= 0 && level > _lastLevel) ShowLevelUp(level);
            _lastLevel = level;
        }

        // ------------------------------------------------------------------ skill bar

        void UpdateSkills()
        {
            if (_skillsDirty && _player != null)
            {
                _skillsDirty = false;
                var skills = _player.GetSocketedActiveSkills();
                for (int i = 0; i < _items.Count; i++)
                {
                    var item = _items[i];
                    item.Ability = skills != null && i < skills.Count ? skills[i] : null;
                    item.Tag = null;
                    if (item.Icon != null)
                    {
                        item.Icon.sprite = item.Ability != null ? item.Ability.Icon : null;
                        item.Icon.enabled = item.Icon.sprite != null;
                    }
                }
            }

            bool mainFound = false;
            foreach (var item in _items)
            {
                // Auto-cast slots are assigned by AutoCastSystem a tick after the gems change, so tag every frame.
                string tag = null;
                if (item.Ability != null && AutoCastSystem.Owns(item.Ability)) tag = "AUTO";
                else if (item.Ability != null && !mainFound) { tag = "ATK"; mainFound = true; }
                if (tag != item.Tag)
                {
                    item.Tag = tag;
                    if (item.Input != null) item.Input.SetActive(tag != null);
                    if (item.InputLabel != null && tag != null) item.InputLabel.text = tag;
                }

                float fraction = 0f, remaining = 0f;
                if (item.Ability != null) SkillCooldownTracker.TryGetByItemName(item.Ability.AbilityName, out fraction, out remaining);
                bool cooling = fraction > 0f;
                if (item.Cooldown == null) continue;
                if (item.Cooldown.activeSelf != cooling) item.Cooldown.SetActive(cooling);
                if (!cooling) continue;
                if (item.CooldownFill != null) item.CooldownFill.fillAmount = fraction;
                if (item.CooldownLabel != null)
                    item.CooldownLabel.text = remaining >= 1f ? remaining.ToString("0") : remaining.ToString("0.0");
            }
        }

        // ------------------------------------------------------------------ flasks

        static readonly EquipmentSlot[] FlaskSlotOrder = { EquipmentSlot.Flask1, EquipmentSlot.Flask2, EquipmentSlot.Flask3 };

        /// <summary>
        /// Flask slots: icon of the equipped flask, the empty part of its charges as the cooldown sweep, and the uses
        /// left under it (gold while its effect runs). Flasks are used automatically.
        /// </summary>
        void UpdateFlasks()
        {
            for (int i = 0; i < _flasks.Count; i++)
            {
                var item = _flasks[i];
                var flask = _inventory != null && i < FlaskSlotOrder.Length
                    ? _inventory.GetEquipped(FlaskSlotOrder[i])?.Data as FlaskItemData : null;
                if (item.Icon != null)
                {
                    var sprite = flask != null ? flask.Icon : null;
                    if (item.Icon.sprite != sprite) item.Icon.sprite = sprite;
                    item.Icon.enabled = sprite != null;
                }

                var state = _flaskService?.StateFor(flask);
                float max = flask != null ? Mathf.Max(1f, flask.MaxCharges) : 1f;
                float charges = state != null ? state.CurrentCharges : max;
                float missing = flask != null ? 1f - Mathf.Clamp01(charges / max) : 0f;
                bool showSweep = missing > 0.01f;
                if (item.Cooldown != null && item.Cooldown.activeSelf != showSweep) item.Cooldown.SetActive(showSweep);
                if (showSweep && item.CooldownFill != null) item.CooldownFill.fillAmount = missing;
                if (item.CooldownLabel != null) item.CooldownLabel.text = "";

                // Uses left (charges / charges per use); gold while the flask's effect runs. Flasks are used automatically.
                string tag = null;
                if (flask != null)
                {
                    int per = Mathf.Max(1, flask.ChargesUsedPerUse);
                    int uses = Mathf.FloorToInt(charges / per), maxUses = Mathf.Max(1, flask.MaxCharges / per);
                    tag = state != null && state.IsActive ? $"<color=#f5d17f>{uses}/{maxUses}</color>" : $"{uses}/{maxUses}";
                }
                if (tag != item.Tag)
                {
                    item.Tag = tag;
                    if (item.Input != null) item.Input.SetActive(tag != null);
                    if (item.InputLabel != null && tag != null) item.InputLabel.text = tag;
                }
            }
        }

        // ------------------------------------------------------------------ waves

        void BindWaves(WaveSystem waves)
        {
            if (_waves == waves) return;
            if (_waves != null) { _waves.Changed -= OnWaveChanged; _waves.ActCleared -= OnActCleared; }
            _waves = waves;
            if (_waves != null) { _waves.Changed += OnWaveChanged; _waves.ActCleared += OnActCleared; }
        }

        void OnWaveChanged(WaveSystem w)
        {
            if (w.Phase != WavePhase.Spawning) return;
            string title = w.Kind == WaveKind.Boss ? "Boss Wave" : w.Kind == WaveKind.MiniBoss ? "Mini Boss" : $"Wave {w.Wave}";
            ShowBanner(title, $"{w.Act.DisplayName}  ·  Monster level {w.MonsterLevel}", BannerTime);
        }

        void OnActCleared(WaveSystem w) => ShowBanner($"{w.Act.DisplayName} cleared!", "The act begins again, stronger", ActBannerTime);

        void UpdateWaves()
        {
            bool active = _waves != null && _waves.Active && _waves.Wave > 0;
            if (_objectives != null && _objectives.activeSelf != active) _objectives.SetActive(active);

            if (active)
            {
                if (_objHeader != null) _objHeader.text = _waves.Loop > 0 ? $"{_waves.Act.DisplayName} +{_waves.Loop}" : _waves.Act.DisplayName;
                SetRow(0, $"Wave {_waves.Wave}/{_waves.WaveCount}");
                SetRow(1, _waves.Phase == WavePhase.Break
                    ? $"Next wave in {Mathf.CeilToInt(_waves.BreakTimeLeft)}s"
                    : $"Monsters left: {_waves.Remaining}");
                SetRow(2, $"Monster level {_waves.MonsterLevel}");
                for (int i = 3; i < _objRows.Count; i++) _objRows[i].SetActive(false);
            }

            if (_bossRoot == null) return;
            bool boss = active && _waves.TryGetBoss(out string name, out var rank, out float life01);
            if (_bossRoot.activeSelf != boss) _bossRoot.SetActive(boss);
            if (!boss) return;
            _waves.TryGetBoss(out name, out rank, out life01);
            if (_bossName != null) _bossName.text = rank == EnemyRank.Boss ? name : $"{name} (Mini Boss)";
            if (_bossHp != null) _bossHp.text = $"{Mathf.CeilToInt(life01 * 100f)}%";
            if (_bossSlider != null) _bossSlider.value = life01;
            if (_bossFill != null) _bossFill.color = rank == EnemyRank.Boss ? BossRed : MiniBossOrange;
        }

        void SetRow(int index, string text)
        {
            if (index >= _objTexts.Count) return;
            if (!_objRows[index].activeSelf) _objRows[index].SetActive(true);
            _objTexts[index].text = text;
        }

        // ------------------------------------------------------------------ banner + level up

        void ShowBanner(string title, string sub, float seconds)
        {
            if (_banner == null) return;
            if (_bannerTitle != null) _bannerTitle.text = title;
            if (_bannerSub != null) _bannerSub.text = sub;
            _bannerTimer = seconds;
            _banner.SetActive(true);
        }

        void ShowLevelUp(int level)
        {
            if (_levelUp == null) return;
            if (_levelUpLevel != null) _levelUpLevel.text = level.ToString();
            _levelUp.SetActive(false); // restart its intro animation
            _levelUp.SetActive(true);
            _levelUpTimer = LevelUpTime;
        }

        void UpdateTimers()
        {
            if (_banner != null && _banner.activeSelf)
            {
                _bannerTimer -= Time.deltaTime;
                if (_bannerGroup != null) _bannerGroup.alpha = Mathf.Clamp01(_bannerTimer / FadeTime);
                if (_bannerTimer <= 0f) _banner.SetActive(false);
            }
            if (_levelUp != null && _levelUp.activeSelf)
            {
                _levelUpTimer -= Time.deltaTime;
                if (_levelUpTimer <= 0f) _levelUp.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A HotBar01 slot in the flask bar: icon, a radial charge overlay and the hotkey number.</summary>
        static SkillItem BindFlask(Transform item)
        {
            var hotkey = FindDeep<Transform>(item, "Input_Hotkey");
            var s = new SkillItem
            {
                Root = item.gameObject,
                Icon = FindDeep<Image>(item, "ICON"),
                CooldownFill = FindDeep<Image>(item, "Charge"),
                Input = hotkey != null ? hotkey.gameObject : null,
                InputLabel = hotkey != null ? hotkey.GetComponentInChildren<TMP_Text>(true) : null,
            };
            s.Cooldown = s.CooldownFill != null ? s.CooldownFill.gameObject : null;
            foreach (var anim in item.GetComponentsInChildren<Animator>(true)) anim.enabled = false;
            if (s.InputLabel != null) s.InputLabel.textWrappingMode = TextWrappingModes.NoWrap;
            if (s.Icon != null) { s.Icon.enabled = false; s.Icon.color = Color.white; }
            if (s.Cooldown != null) s.Cooldown.SetActive(false);
            if (s.Input != null) s.Input.SetActive(false);
            return s;
        }

        static SkillItem BindItem(Transform item)
        {
            // ARPGBar05 names the slot HUD_ActionBar_Item, ARPGBar02 HUD_ActionBar_CooldownItem01: take the first child.
            var holder = item.Find("MASK/Item");
            var slot = holder != null && holder.childCount > 0 ? holder.GetChild(0) : null;
            var s = new SkillItem
            {
                Root = item.gameObject,
                Icon = Find<Image>(slot, "Item/ICON"),
                Cooldown = slot != null ? slot.Find("Cooldown")?.gameObject : null,
                CooldownFill = Find<Image>(slot, "Cooldown/SPR_Cooldown"),
                CooldownLabel = Find<TMP_Text>(slot, "Cooldown/Label_CooldownTime"),
                Input = item.Find("Input")?.gameObject,
                InputLabel = Find<TMP_Text>(item, "Input/Input"),
            };
            if (s.CooldownFill != null && s.CooldownFill.type != Image.Type.Filled)
            {
                s.CooldownFill.type = Image.Type.Filled;
                s.CooldownFill.fillMethod = Image.FillMethod.Radial360;
                s.CooldownFill.fillOrigin = (int)Image.Origin360.Top;
                s.CooldownFill.fillClockwise = false;
            }
            // The slot's cooldown animator keys the icon sprite; the cooldown is driven from code instead.
            var anim = slot != null ? slot.GetComponent<Animator>() : null;
            if (anim != null) anim.enabled = false;
            var buttonAnim = item.GetComponent<Animator>(); // hover / press states: the HUD takes no input
            if (buttonAnim != null) buttonAnim.enabled = false;
            if (s.InputLabel != null) s.InputLabel.textWrappingMode = TextWrappingModes.NoWrap;
            if (s.Icon != null) { s.Icon.enabled = false; s.Icon.color = Color.white; }
            if (s.Cooldown != null) s.Cooldown.SetActive(false);
            if (s.Input != null) s.Input.SetActive(false);
            return s;
        }

        /// <summary>
        /// Raises <paramref name="text"/>'s font size so it shows at least <paramref name="minUnits"/> canvas units
        /// after the scale of its parents (the HUD prefab places Synty parts scaled down).
        /// </summary>
        void ReadableSize(TMP_Text text, float minUnits)
        {
            if (text == null) return;
            float scale = 1f;
            for (var t = text.transform; t != null && t != transform; t = t.parent) scale *= t.localScale.y;
            if (scale <= 0f) return;
            text.enableAutoSizing = false;
            float shown = text.fontSize * scale;
            if (shown < minUnits) text.fontSize = minUnits / scale;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        static void PrepareSlider(Slider s)
        {
            if (s == null) return;
            s.interactable = false;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.wholeNumbers = false;
        }

        static void SetFraction(Slider s, float current, float max)
        {
            if (s != null) s.value = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        }

        static T Find<T>(Transform root, string path) where T : Component
        {
            if (root == null) return null;
            var t = root.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }

        static T FindDeep<T>(Transform root, string name) where T : Component
        {
            foreach (var c in root.GetComponentsInChildren<T>(true))
                if (c.name == name) return c;
            return null;
        }
    }
}
