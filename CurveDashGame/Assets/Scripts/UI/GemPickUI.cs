using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Pick-1-of-3 gem screen for <see cref="GemOfferService"/>, opened by picking up a gem drop. Each card shows the
    /// gem in a diamond socket, what it does and where it will be socketed. The game is paused while it is open.
    /// Self-bootstrapping; sits between the loot pick and the boon pick.
    /// </summary>
    public class GemPickUI : MonoBehaviour
    {
        const int SortingOrder = 32200;
        static readonly Color PickColor = new Color(0.22f, 0.48f, 0.26f, 1f);
        static readonly Color SkillColor = new Color(0.55f, 0.78f, 1f, 1f);
        static readonly Color SupportColor = new Color(0.6f, 0.9f, 0.6f, 1f);

        static GemPickUI _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[GemPickUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GemPickUI>();
        }

        GemOfferService _service;
        SkillLoadoutService _skills;
        GemLevelService _levels;
        Canvas _canvas;
        RectTransform _root;
        Text _subtitle;
        RectTransform _cards;

        void Awake()
        {
            UIKit.EnsureEventSystem();
            Build();
            _root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_service == null) TryBind();
        }

        void TryBind()
        {
            var c = GameInstaller.GlobalContainer;
            if (c == null) return;
            _service = c.TryResolve<GemOfferService>();
            if (_service == null) return;
            _skills = c.TryResolve<SkillLoadoutService>();
            _levels = c.TryResolve<GemLevelService>();
            _service.OfferChanged += Show;
            _service.OfferClosed += Hide;
            if (_service.CurrentOffer != null) Show(_service.CurrentOffer);
        }

        void OnDestroy()
        {
            if (_service == null) return;
            _service.OfferChanged -= Show;
            _service.OfferClosed -= Hide;
        }

        void Build()
        {
            _canvas = UIKit.Canvas(transform, "GemPickCanvas", SortingOrder);
            _root = UIKit.Dim(_canvas.transform, 0.8f);

            var panel = UIKit.Panel(SafeArea.Create(_root), "Panel");
            var prt = panel.rectTransform;
            // Full width of the safe area up to 1500 (portrait phones are narrower), fixed height, centred.
            prt.anchorMin = new Vector2(0f, 0.5f);
            prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(-40f, 900f);
            var fitter = prt.gameObject.AddComponent<MaxWidth>();
            fitter.Max = 1500f;
            UIKit.Vertical(prt, 16f, new RectOffset(30, 30, 26, 30));

            UIKit.Size(UIKit.Header(prt, "Choose a Skill Gem", 46), minHeight: 64f);
            _subtitle = UIKit.Text(prt, "", 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.72f, 0.65f));
            UIKit.Size(_subtitle, minHeight: 34f);

            _cards = UIKit.Rect(prt, "Cards", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(_cards, 18f);
            hl.childForceExpandHeight = true;
            UIKit.Size(_cards, flexibleHeight: 1f);
        }

        void Show(GemOfferService.Offer offer)
        {
            _root.gameObject.SetActive(true);
            string queued = _service.Queued > 0 ? $"   ·   {_service.Queued} more waiting" : "";
            _subtitle.text = $"It is socketed for you{queued}";
            UIKit.Clear(_cards);
            for (int i = 0; i < offer.Gems.Count; i++) Card(offer.Gems[i], i);
        }

        void Card(GemItemData gem, int index)
        {
            bool support = SkillLoadoutService.IsSupport(gem);
            var color = support ? SupportColor : SkillColor;
            var panel = UIKit.Panel(_cards, gem.name, 0.9f);
            var rt = panel.rectTransform;
            UIKit.Vertical(rt, 12f, new RectOffset(28, 28, 24, 28));
            var le = UIKit.Size(panel, 0f, -1f, 1f);
            le.preferredWidth = 0f; // equal thirds whatever the text length

            UIKit.Size(UIKit.Text(rt, support ? "SUPPORT GEM" : "SKILL GEM", 20, TextAnchor.MiddleCenter, color), minHeight: 30f);

            var socketRow = UIKit.Rect(rt, "Socket", typeof(HorizontalLayoutGroup));
            var shl = UIKit.Horizontal(socketRow, 0f, null, false);
            shl.childAlignment = TextAnchor.MiddleCenter;
            UIKit.Size(socketRow, minHeight: 170f);
            GemSlotWidget.Create(socketRow, 170f, GemSlotWidget.IconOf(gem));

            var name = UIKit.Header(rt, SkillsScreen.Name(gem), 34);
            name.color = color;
            UIKit.Size(name, minHeight: 50f).preferredHeight = -1f; // long names wrap to two lines

            int level = _levels != null && gem.EmbeddedAbility != null ? _levels.GetLevel(gem.EmbeddedAbility) : 1;
            var desc = UIKit.Text(rt, $"<color=#c8d0dc>{SkillsScreen.Describe(gem)}</color>\n<size=20><color=#8a93a3>Level {level}</color></size>", 24, TextAnchor.UpperCenter);
            UIKit.Size(desc, flexibleHeight: 1f);

            UIKit.Size(UIKit.Text(rt, Destination(gem), 22, TextAnchor.MiddleCenter), minHeight: 60f);

            int i = index;
            var b = UIKit.Button(rt, "Take", PickColor, () => _service?.Pick(i), 30, 92f);
            UIKit.Size(b, minHeight: 92f);
        }

        string Destination(GemItemData gem)
        {
            if (_skills == null) return "";
            if (_skills.IsKnown(gem)) return $"<color=#f5d17f>Already known: +1 {CurrencyWallet.DisplayName(CraftCurrency.Reroll)}</color>";
            int slot = _skills.PlacementFor(gem);
            if (slot < 0)
                return SkillLoadoutService.IsSupport(gem)
                    ? "<color=#8a93a3>No room next to a skill it supports: open Skills to use it</color>"
                    : "<color=#8a93a3>No free slot: open Skills to use it</color>";
            if (!SkillLoadoutService.IsSupport(gem)) return $"<color=#7fdc7f>Goes to slot {slot + 1}</color>";
            var active = _skills.GetSlot(slot).Active;
            return $"<color=#7fdc7f>Links to {SkillsScreen.Name(active)} (slot {slot + 1})</color>";
        }

        void Hide() => _root.gameObject.SetActive(false);

        /// <summary>Caps a stretched panel's width (keeps it centred) so it does not get too wide on landscape screens.</summary>
        sealed class MaxWidth : MonoBehaviour
        {
            public float Max = 1500f;

            void LateUpdate()
            {
                var rt = (RectTransform)transform;
                var parent = rt.parent as RectTransform;
                if (parent == null) return;
                float inset = Mathf.Max(40f, parent.rect.width - Max);
                if (!Mathf.Approximately(rt.sizeDelta.x, -inset)) rt.sizeDelta = new Vector2(-inset, rt.sizeDelta.y);
            }
        }
    }
}
