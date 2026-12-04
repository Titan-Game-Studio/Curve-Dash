using System.Collections.Generic;
using System.Text;
using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Pick-1-of-3 loot screen for <see cref="LootOfferService"/>: three item cards with their mods, what they
    /// replace and the DPS / EHP change, craft buttons per card, plus Reroll and Salvage all. The game is paused
    /// while it is open. Self-bootstrapping.
    /// </summary>
    public class LootPickUI : MonoBehaviour
    {
        const int SortingOrder = 32000;
        static readonly Color PickColor = new Color(0.22f, 0.48f, 0.26f, 1f);
        static readonly Color SalvageColor = new Color(0.50f, 0.24f, 0.22f, 1f);
        static readonly Color RerollColor = new Color(0.22f, 0.32f, 0.52f, 1f);
        static readonly Color CraftColor = new Color(0.30f, 0.26f, 0.20f, 1f);

        static LootPickUI _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[LootPickUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<LootPickUI>();
        }

        LootOfferService _service;
        CurrencyWallet _wallet;
        PlayerInventoryService _inventory;
        ItemRollService _craft;

        Canvas _canvas;
        RectTransform _root;
        Text _subtitle;
        RectTransform _cards;
        RectTransform _currencyBar;
        Button _rerollButton;
        Text _rerollLabel;
        Text _toast;
        float _toastUntil;
        string _cardMessage;
        int _messageCard = -1;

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

        SkillLoadoutService _skills;

        void TryBind()
        {
            var c = GameInstaller.GlobalContainer;
            if (c == null) return;
            _service = c.TryResolve<LootOfferService>();
            if (_service == null) return;
            _wallet = c.TryResolve<CurrencyWallet>();
            _inventory = c.TryResolve<PlayerInventoryService>();
            _craft = c.TryResolve<ItemRollService>();
            _service.OfferChanged += OnOfferChanged;
            _service.OfferClosed += OnOfferClosed;
            _service.Resolved += ShowToast;
            _skills = c.TryResolve<SkillLoadoutService>();
            if (_skills != null) _skills.Learned += ShowToast;
            if (_service.Current != null) OnOfferChanged(_service.Current);
        }

        void OnDestroy()
        {
            if (_service == null) return;
            _service.OfferChanged -= OnOfferChanged;
            _service.OfferClosed -= OnOfferClosed;
            _service.Resolved -= ShowToast;
            if (_skills != null) _skills.Learned -= ShowToast;
        }

        void OnOfferChanged(LootOfferService.Offer offer)
        {
            _root.gameObject.SetActive(true);
            Rebuild(offer);
        }

        void OnOfferClosed()
        {
            _root.gameObject.SetActive(false);
            _messageCard = -1;
        }

        void ShowToast(string message)
        {
            _messageCard = -1;
            if (_toast == null || string.IsNullOrEmpty(message)) return;
            _toast.text = message;
            _toast.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + 2.5f;
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            _canvas = UIKit.Canvas(transform, "LootPickCanvas", SortingOrder);
            _root = UIKit.Dim(_canvas.transform, 0.78f);

            var panel = UIKit.Panel(SafeArea.Create(_root), "Panel");
            var prt = panel.rectTransform;
            // Landscape: three wide cards side by side. Portrait (1080 wide): narrower and taller cards.
            UIKit.Fit(prt, 1640f, 1400f);
            UIKit.Vertical(prt, 18f, new RectOffset(26, 26, 26, 26));

            UIKit.Size(UIKit.Header(prt, "Choose Your Loot", 46), minHeight: 64f);
            _subtitle = UIKit.Text(prt, "", 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.72f, 0.65f));
            UIKit.Size(_subtitle, minHeight: 34f);

            _cards = UIKit.Rect(prt, "Cards", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(_cards, 14f);
            hl.childForceExpandHeight = true;
            hl.childAlignment = TextAnchor.UpperCenter;
            UIKit.Size(_cards, flexibleHeight: 1f);

            _currencyBar = UIKit.Rect(prt, "Currency", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(_currencyBar, 10f);
            UIKit.Size(_currencyBar, minHeight: 64f);

            var actions = UIKit.Rect(prt, "Actions", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(actions, 18f);
            UIKit.Size(actions, minHeight: 96f);
            _rerollButton = UIKit.Button(actions, "Reroll", RerollColor, OnReroll, 30, 96f);
            _rerollLabel = _rerollButton.GetComponentInChildren<Text>();
            UIKit.Button(actions, "Salvage All", SalvageColor, () => _service?.SalvageAll(), 30, 96f);

            _toast = UIKit.Text(_canvas.transform, "", 30, TextAnchor.MiddleCenter, UITheme.Gold);
            var trt = _toast.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.5f);
            trt.anchorMax = new Vector2(1f, 0.5f);
            trt.sizeDelta = new Vector2(-80f, 120f);
            trt.anchoredPosition = new Vector2(0f, 200f);
            _toast.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            _toast.gameObject.SetActive(false);
        }

        void Rebuild(LootOfferService.Offer offer)
        {
            if (offer == null) return;
            string queued = _service.Queued > 0 ? $"   ·   {_service.Queued} more waiting" : "";
            _subtitle.text = $"Item level {offer.ItemLevel}{queued}";

            UIKit.Clear(_cards);
            for (int i = 0; i < offer.Options.Count; i++) BuildCard(offer.Options[i], i);

            UIKit.Clear(_currencyBar);
            foreach (var c in CurrencyWallet.All)
            {
                var cell = UIKit.Rect(_currencyBar, c.ToString(), typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(cell, 6f, null, false);
                UIKit.Icon(cell, _wallet?.Icon(c), 44f);
                // Portrait has no room for the names: the icons say which currency it is.
                string name = UIKit.Portrait ? "" : $"  <size=20>{CurrencyWallet.DisplayName(c)}</size>";
                var t = UIKit.Text(cell, $"{_wallet?.Get(c) ?? 0}{name}", 24);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            int shards = _wallet?.Get(CraftCurrency.Reroll) ?? 0;
            _rerollLabel.text = $"Reroll  <size=22>(1 shard · {shards})</size>";
            _rerollButton.interactable = shards > 0;
        }

        void BuildCard(CurveDashItem item, int index)
        {
            var card = UIKit.Panel(_cards, "Card" + index, 0.9f);
            var crt = card.rectTransform;
            UIKit.Vertical(crt, 10f, new RectOffset(26, 26, 18, 16)); // text clear of the frame art
            var cle = UIKit.Size(card, flexibleWidth: 1f);
            cle.minWidth = cle.preferredWidth = 0f; // equal thirds whatever the text length (UI_GUIDE §7)

            // Icon on a slot frame, tinted border by rarity.
            var iconRow = UIKit.Rect(crt, "IconRow", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(iconRow, 0f, null, false);
            var frame = UIKit.Slot(iconRow, "Frame");
            UIKit.Size(frame, 150f, 150f);
            var icon = UIKit.Icon(frame.transform, ItemTooltipText.IconOf(item.Data), 128f);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var title = UIKit.Text(crt, ItemTooltipText.Title(item), 26, TextAnchor.MiddleCenter);
            UIKit.Size(title, minHeight: 40f).preferredHeight = -1f; // long names wrap
            UIKit.Text(crt, $"<color=#9a958a>{item.EffectiveRarity} {ItemTooltipText.TypeLabel(item.Data)}</color>", 20, TextAnchor.MiddleCenter);

            // What it replaces and what it does to the build.
            var slot = _inventory?.TargetSlotFor(item.Data);
            var replaced = slot.HasValue ? _inventory.GetEquipped(slot.Value) : null;
            string replaceLine = replaced != null ? $"Replaces {ItemTooltipText.Title(replaced)}" : "<color=#7fdc7f>Empty slot</color>";
            UIKit.Text(crt, $"<size=20>{replaceLine}</size>", 20, TextAnchor.MiddleCenter);
            UIKit.Text(crt, CompareLines(item, slot), 22, TextAnchor.MiddleCenter);

            // Mods scroll in the space left over, so the craft row and Pick never cover them.
            var modList = UIKit.Scroll(crt, "Mods", 0f);
            UIKit.Size(modList.parent.parent, flexibleHeight: 1f).minHeight = 60f;
            UIKit.Text(modList, ModLines(item), 20, TextAnchor.UpperCenter);

            if (_messageCard == index && !string.IsNullOrEmpty(_cardMessage))
                UIKit.Text(crt, $"<color=#e07070>{_cardMessage}</color>", 20, TextAnchor.MiddleCenter);

            if (ItemRollService.CanRoll(item))
            {
                var craftRow = UIKit.Rect(crt, "Craft", typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(craftRow, 6f);
                UIKit.Size(craftRow, minHeight: 76f);
                foreach (var c in ItemRollService.CraftActions) CraftButton(craftRow, item, index, c);
            }

            UIKit.Button(crt, "Pick", PickColor, () => _service?.Pick(index), 32, 96f);
        }

        void CraftButton(Transform parent, CurveDashItem item, int index, CraftCurrency currency)
        {
            bool ok = _craft != null && _craft.IsEligible(item, currency, out _);
            // Icon only: the counts are in the currency bar under the cards (no need to repeat them per card).
            var b = UIKit.Button(parent, "", CraftColor, () => OnCraft(index, currency), 22, 76f);
            b.interactable = ok;
            b.GetComponentInChildren<Text>().text = "";
            var icon = UIKit.Icon(b.transform, _wallet?.Icon(currency), 50f);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            icon.color = ok ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            icon.GetComponent<LayoutElement>().ignoreLayout = true;
        }

        void OnCraft(int index, CraftCurrency currency)
        {
            var result = _service.Craft(index, currency);
            _messageCard = result.Success ? -1 : index;
            _cardMessage = result.Message;
            if (!result.Success) Rebuild(_service.Current);
        }

        void OnReroll()
        {
            _messageCard = -1;
            _service?.Reroll();
        }

        // ------------------------------------------------------------------ text

        static string CompareLines(CurveDashItem item, EquipmentSlot? slot)
        {
            var calc = PlayerCalcService.Current;
            if (calc == null || !slot.HasValue) return "";
            ItemComparison c;
            try { c = calc.Compare(item, slot.Value); }
            catch (System.Exception) { return ""; }
            if (c == null) return "";
            return Delta("DPS", c.DeltaDps, c.DpsPercent) + "\n" + Delta("EHP", c.DeltaEhp, c.EhpPercent);
        }

        static string Delta(string label, float delta, float percent)
        {
            string color = delta > 0.05f ? "7fdc7f" : delta < -0.05f ? "e07070" : "8a8f9c";
            string sign = delta > 0.05f ? "+" : "";
            return $"{label} <color=#{color}>{sign}{delta:0.#} ({sign}{percent:0.#}%)</color>";
        }

        static string ModLines(CurveDashItem item)
        {
            var sb = new StringBuilder(200);
            var d = item.Data;
            switch (d)
            {
                case WeaponData w:
                    sb.Append($"<color=#ffe28a>{Mathf.RoundToInt(w.BaseMinDamage)}–{Mathf.RoundToInt(w.BaseMaxDamage)}</color> damage  ·  {w.BaseAttackSpeed:0.##} APS\n");
                    break;
                case FlaskItemData f:
                    sb.Append($"Recovers <color=#ffe28a>{f.RecoveryAmount:0}</color> over {f.Duration:0.#}s\n");
                    break;
            }
            var baseMods = d.GetStatModifiers();
            if (baseMods != null)
                foreach (var m in baseMods) if (m != null) sb.Append("<color=#c8d0dc>").Append(ItemTooltipText.ModLine(m)).Append("</color>\n");
            if (item.HasRolledAffixes)
                foreach (var m in item.RolledAffixes) if (m != null) sb.Append("<color=#8f9cff>").Append(ItemTooltipText.ModLine(m)).Append("</color>\n");
            return sb.ToString().TrimEnd('\n');
        }
    }
}
