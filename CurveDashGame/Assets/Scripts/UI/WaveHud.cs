using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Arena HUD: act / wave counter and monsters left at the top, a boss life bar while a mini boss or boss is
    /// alive, and a short banner when a wave starts or the act is cleared. Reads <see cref="WaveSystem.Current"/>.
    /// Self-instantiating like the skill bar; hidden outside arena play.
    /// </summary>
    public class WaveHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (GameHud.Available || FindAnyObjectByType<WaveHud>() != null) return; // replaced by the Synty HUD
            var go = new GameObject("[WaveHUD]");
            DontDestroyOnLoad(go);
            go.AddComponent<WaveHud>();
        }

        const float BannerTime = 2f;
        const float ActBannerTime = 3.5f;
        const float BossBarWidth = 620f;

        static readonly Color BossRed = new Color(0.78f, 0.12f, 0.1f, 1f);
        static readonly Color MiniBossOrange = new Color(0.9f, 0.5f, 0.1f, 1f);

        Font _font;
        GameObject _root;
        Text _waveText, _leftText, _bannerText, _bossName;
        GameObject _bossBar;
        RectTransform _bossFill;
        Image _bossFillImage;
        WaveSystem _waves;
        float _bannerTimer;

        void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            Build();
            _root.SetActive(false);
        }

        void OnDestroy() => Bind(null);

        void Bind(WaveSystem waves)
        {
            if (_waves == waves) return;
            if (_waves != null) { _waves.Changed -= OnChanged; _waves.ActCleared -= OnActCleared; }
            _waves = waves;
            if (_waves != null) { _waves.Changed += OnChanged; _waves.ActCleared += OnActCleared; }
        }

        void OnChanged(WaveSystem w)
        {
            if (w.Phase != WavePhase.Spawning) return;
            string title = w.Kind == WaveKind.Boss ? "Boss Wave" : w.Kind == WaveKind.MiniBoss ? "Mini Boss" : $"Wave {w.Wave}";
            ShowBanner(w.Loop > 0 ? $"{title}\n<size=34>Monster level {w.MonsterLevel}</size>" : title, BannerTime);
        }

        void OnActCleared(WaveSystem w) => ShowBanner($"{w.Act.DisplayName} cleared!", ActBannerTime);

        void ShowBanner(string text, float seconds)
        {
            _bannerText.text = text;
            _bannerTimer = seconds;
        }

        void LateUpdate()
        {
            Bind(WaveSystem.Current);
            bool show = _waves != null && _waves.Active && _waves.Wave > 0;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            _waveText.text = $"{_waves.Act.DisplayName}  ·  Wave {_waves.Wave}/{_waves.WaveCount}";
            _leftText.text = _waves.Phase == WavePhase.Break
                ? $"Next wave in {Mathf.CeilToInt(_waves.BreakTimeLeft)}s"
                : $"Monsters left: {_waves.Remaining}";

            _bannerTimer -= Time.deltaTime;
            _bannerText.gameObject.SetActive(_bannerTimer > 0f);
            if (_bannerTimer > 0f)
            {
                var c = _bannerText.color;
                c.a = Mathf.Clamp01(_bannerTimer / 0.4f);
                _bannerText.color = c;
            }

            bool boss = _waves.TryGetBoss(out string name, out var rank, out float life);
            _bossBar.SetActive(boss);
            if (boss)
            {
                _bossName.text = rank == EnemyRank.Boss ? name : $"{name} (Mini Boss)";
                _bossFill.sizeDelta = new Vector2(BossBarWidth * life, _bossFill.sizeDelta.y);
                _bossFillImage.color = rank == EnemyRank.Boss ? BossRed : MiniBossOrange;
            }
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvasGO = new GameObject("WaveCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 490; // under the skill bar (500) and popups
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = canvasGO;

            _waveText = MakeText("Wave", canvasGO.transform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 60f), 40, FontStyle.Bold);
            _leftText = MakeText("Left", canvasGO.transform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(900f, 44f), 30, FontStyle.Normal);
            _leftText.color = new Color(1f, 1f, 1f, 0.85f);

            _bannerText = MakeText("Banner", canvasGO.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(1000f, 200f), 72, FontStyle.Bold);
            _bannerText.supportRichText = true;
            _bannerText.color = new Color(1f, 0.9f, 0.55f, 1f);
            var outline = _bannerText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(3f, -3f);

            // Boss bar: dark frame + left-anchored fill whose width tracks life.
            _bossBar = new GameObject("BossBar", typeof(RectTransform), typeof(Image));
            var barRt = (RectTransform)_bossBar.transform;
            barRt.SetParent(canvasGO.transform, false);
            barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -250f);
            barRt.sizeDelta = new Vector2(BossBarWidth + 8f, 34f);
            var frame = _bossBar.GetComponent<Image>();
            frame.color = new Color(0f, 0f, 0f, 0.7f);
            frame.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            _bossFill = (RectTransform)fill.transform;
            _bossFill.SetParent(barRt, false);
            _bossFill.anchorMin = _bossFill.anchorMax = new Vector2(0f, 0.5f);
            _bossFill.pivot = new Vector2(0f, 0.5f);
            _bossFill.anchoredPosition = new Vector2(4f, 0f);
            _bossFill.sizeDelta = new Vector2(BossBarWidth, 26f);
            _bossFillImage = fill.GetComponent<Image>();
            _bossFillImage.raycastTarget = false;

            _bossName = MakeText("BossName", barRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BossBarWidth, 34f), 24, FontStyle.Bold);
            _bossBar.SetActive(false);
        }

        Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, anchor.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.supportRichText = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
