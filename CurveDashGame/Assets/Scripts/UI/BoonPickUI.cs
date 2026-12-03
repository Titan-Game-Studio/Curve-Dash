using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Pick-1-of-3 run boon screen for <see cref="RunBoonService"/>, shown after a mini boss or boss wave. The game is
    /// paused while it is open. Self-bootstrapping; sits above the loot pick so a boss reward is chosen first.
    /// </summary>
    public class BoonPickUI : MonoBehaviour
    {
        const int SortingOrder = 32500;
        static readonly Color PickColor = new Color(0.22f, 0.48f, 0.26f, 1f);

        static BoonPickUI _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[BoonPickUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BoonPickUI>();
        }

        RunBoonService _service;
        Canvas _canvas;
        RectTransform _root;
        Text _title;
        Text _subtitle;
        RectTransform _cards;
        Text _toast;
        float _toastUntil;
        readonly List<string> _lines = new List<string>();

        void Awake()
        {
            UIKit.EnsureEventSystem();
            Build();
            _root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_service == null) TryBind();
            if (_toast != null && _toast.gameObject.activeSelf && Time.unscaledTime > _toastUntil) _toast.gameObject.SetActive(false);
        }

        void TryBind()
        {
            var c = GameInstaller.GlobalContainer;
            if (c == null) return;
            _service = c.TryResolve<RunBoonService>();
            if (_service == null) return;
            _service.OfferChanged += Show;
            _service.OfferClosed += Hide;
            _service.Picked += Toast;
            if (_service.CurrentOffer != null) Show(_service.CurrentOffer);
        }

        void OnDestroy()
        {
            if (_service == null) return;
            _service.OfferChanged -= Show;
            _service.OfferClosed -= Hide;
            _service.Picked -= Toast;
        }

        void Build()
        {
            _canvas = UIKit.Canvas(transform, "BoonPickCanvas", SortingOrder);
            _root = UIKit.Dim(_canvas.transform, 0.8f);

            var panel = UIKit.Panel(SafeArea.Create(_root), "Panel");
            var prt = panel.rectTransform;
            _fit = UIKit.Fit(prt, 1500f, 820f); // shrinks to the 1080-wide portrait screen with a 20 margin
            UIKit.Vertical(prt, 16f, new RectOffset(30, 30, 26, 30));

            _title = UIKit.Header(prt, "Choose a Boon", 46);
            UIKit.Size(_title, minHeight: 64f);
            _subtitle = UIKit.Text(prt, "", 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.72f, 0.65f));
            UIKit.Size(_subtitle, minHeight: 34f);

            _cards = UIKit.Rect(prt, "Cards", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(_cards, 18f);
            hl.childForceExpandHeight = true;
            UIKit.Size(_cards, flexibleHeight: 1f);

            _toast = UIKit.Text(_canvas.transform, "", 30, TextAnchor.MiddleCenter, UITheme.Gold);
            var trt = _toast.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.5f);
            trt.anchorMax = new Vector2(1f, 0.5f);
            trt.sizeDelta = new Vector2(-80f, 120f);
            trt.anchoredPosition = new Vector2(0f, 260f);
            _toast.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            _toast.gameObject.SetActive(false);
        }

        FitBox _fit;

        void Show(RunBoonService.Offer offer)
        {
            _fit.MaxHeight = UIKit.Portrait ? 1000f : 820f; // narrow portrait cards need more height for the text
            _root.gameObject.SetActive(true);
            _title.text = offer.Source == WaveKind.Boss ? "Act Boss Defeated" : "Mini Boss Defeated";
            int taken = _service.Taken.Count;
            _subtitle.text = taken > 0 ? $"Choose a boon for this run   ·   {taken} boon(s) so far" : "Choose a boon for this run";

            UIKit.Clear(_cards);
            for (int i = 0; i < offer.Boons.Count; i++) Card(offer.Boons[i], i);
        }

        void Card(BoonDef boon, int index)
        {
            var color = BoonCatalog.RarityColor(boon.Rarity);
            var panel = UIKit.Panel(_cards, boon.Name, 0.9f);
            var rt = panel.rectTransform;
            UIKit.Vertical(rt, 14f, new RectOffset(36, 36, 28, 28)); // text clear of the frame art
            var le = UIKit.Size(panel, flexibleWidth: 1f);
            le.minWidth = le.preferredWidth = 0f; // equal thirds whatever the text length

            UIKit.Size(UIKit.Text(rt, boon.Rarity.ToString().ToUpperInvariant(), 20, TextAnchor.MiddleCenter, color), minHeight: 30f);
            var name = UIKit.Header(rt, boon.Name, UIKit.Portrait ? 32 : 36);
            name.color = color;
            UIKit.Size(name, minHeight: 56f).preferredHeight = -1f; // long names wrap

            int have = _service.Stacks(boon);
            int max = Mathf.Max(1, boon.MaxStacks);
            string stack = max > 1 ? $"Stack {have + 1} / {max}" : "Once per run";
            UIKit.Size(UIKit.Text(rt, $"<color=#8a93a3>{stack}</color>", 20, TextAnchor.MiddleCenter), minHeight: 30f);

            _lines.Clear();
            ModText.Describe(boon.Mods, _lines);
            var mods = UIKit.Text(rt, $"<color=#9bd88f>{string.Join("\n", _lines)}</color>", UIKit.Portrait ? 24 : 26, TextAnchor.UpperCenter);
            UIKit.Size(mods, flexibleHeight: 1f);

            int i = index;
            var b = UIKit.Button(rt, "Take", PickColor, () => _service?.Pick(i), 30, 92f);
            UIKit.Size(b, minHeight: 92f);
        }

        void Hide() => _root.gameObject.SetActive(false);

        void Toast(string message)
        {
            if (_toast == null || string.IsNullOrEmpty(message)) return;
            _toast.text = message;
            _toast.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + 2.5f;
        }
    }
}
