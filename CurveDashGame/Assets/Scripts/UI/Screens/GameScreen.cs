using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Base for the full-screen menus opened from <see cref="GameMenuUI"/> (equipment, character, skills): a dimmed
    /// backdrop, a framed panel with a title and a close button, and a game pause while open.
    /// </summary>
    public abstract class GameScreen : MonoBehaviour
    {
        protected const int SortingOrder = 31000; // above the HUD, under the loot pick
        protected static readonly Color CloseColor = new Color(0.45f, 0.18f, 0.18f, 1f);

        protected Canvas Canvas;
        protected RectTransform Root;
        protected RectTransform Body;
        protected Text Title;

        public bool IsOpen => Root != null && Root.gameObject.activeSelf;

        protected abstract string ScreenTitle { get; }

        /// <summary>Fills <see cref="Body"/> with the screen's current state.</summary>
        protected abstract void Refresh();

        protected T Resolve<T>() where T : class =>
            GameInstaller.GlobalContainer != null ? GameInstaller.GlobalContainer.TryResolve<T>() : null;

        protected virtual void Awake()
        {
            UIKit.EnsureEventSystem();
            Canvas = UIKit.Canvas(transform, GetType().Name + "Canvas", SortingOrder);
            Root = UIKit.Dim(Canvas.transform, 0.75f);

            var panel = UIKit.Panel(SafeArea.Create(Root), "Panel"); // the dim covers the notch, the panel avoids it
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(1f, 1f);
            prt.offsetMin = new Vector2(20f, 20f);
            prt.offsetMax = new Vector2(-20f, -20f);
            UIKit.Vertical(prt, 14f, new RectOffset(28, 28, 22, 26));

            var header = UIKit.Rect(prt, "Header", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(header, 10f, null, false);
            UIKit.Size(header, minHeight: 80f);
            Title = UIKit.Header(header, ScreenTitle, 46);
            UIKit.Size(Title, flexibleWidth: 1f);
            var close = UIKit.Button(header, "X", CloseColor, Close, 34, 76f);
            UIKit.Size(close, 90f, 76f, 0f);

            Body = UIKit.Rect(prt, "Body", typeof(VerticalLayoutGroup));
            UIKit.Vertical(Body, 14f);
            UIKit.Size(Body, flexibleHeight: 1f);

            Root.gameObject.SetActive(false);
        }

        /// <summary>True while built for a portrait screen: stack columns top to bottom (UI_GUIDE §7).</summary>
        protected bool Portrait { get; private set; }

        protected virtual void Update()
        {
            // Rotating the phone while a screen is open rebuilds it for the new orientation.
            if (IsOpen && Portrait != UIKit.Portrait) { Portrait = UIKit.Portrait; Refresh(); }
        }

        public void Open()
        {
            if (IsOpen) return;
            Portrait = UIKit.Portrait;
            Root.gameObject.SetActive(true);
            GamePause.Request(this);
            OnOpened();
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            Root.gameObject.SetActive(false);
            GamePause.Release(this);
            OnClosed();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        protected virtual void OnOpened() { }
        protected virtual void OnClosed() { }

        protected virtual void OnDestroy() => GamePause.Release(this);

        /// <summary>A row of the four wallet currencies with their counts.</summary>
        protected static void CurrencyBar(Transform parent, CurrencyWallet wallet)
        {
            var bar = UIKit.Rect(parent, "Currency", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(bar, 10f);
            UIKit.Size(bar, minHeight: 60f);
            foreach (var c in CurrencyWallet.All)
            {
                var cell = UIKit.Rect(bar, c.ToString(), typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(cell, 6f, null, false);
                UIKit.Icon(cell, wallet?.Icon(c), 44f);
                var t = UIKit.Text(cell, $"{wallet?.Get(c) ?? 0}  <size=18>{CurrencyWallet.DisplayName(c)}</size>", 24);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }
    }
}
