using System.Collections.Generic;
using GDS.Core;
using GDS.Core.Events;
using GDS.Core.UGUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace STG.CurveDash
{
    /// <summary>
    /// Pointer (mouse or touch) driver for the inventory, adapted from GDS's DragAndDropSystem:
    /// drag past a threshold picks an item up, release places it; a tap without drag opens the item's action sheet.
    /// </summary>
    public class CurveDashInventoryInput : MonoBehaviour
    {
        [SerializeField] private GameObject ghostPrefab;
        [Tooltip("Minimum drag distance (pixels) before an item is picked up")]
        [SerializeField] private int dragThreshold = 24;

        private readonly List<RaycastResult> _results = new List<RaycastResult>();
        private PointerEventData _eventData;
        private CurveDashInventoryStore _store;
        private GameObject _ghostView;
        private IItemView _ghostItemView;

        private Vector2 _downPos;
        private Vector2 _pointerPos;
        private bool _pressed;
        private readonly ItemContext _downContext = new ItemContext();

        private void Awake()
        {
            _store = GetComponentInParent<CurveDashInventoryStore>() ?? CurveDashInventoryStore.Instance;
            if (ghostPrefab != null)
            {
                _ghostView = ghostPrefab.scene.IsValid() ? ghostPrefab : Instantiate(ghostPrefab, transform.root);
                _ghostView.SetActive(false);
                _ghostItemView = _ghostView.GetComponent<IItemView>();
            }
        }

        private void OnEnable() { if (_store != null) _store.Ghost.OnChange += OnGhostChange; }
        private void OnDisable() { if (_store != null) _store.Ghost.OnChange -= OnGhostChange; _pressed = false; _downContext.Clear(); }

        private void OnGhostChange(IItemContext context)
        {
            if (_ghostView == null) return;
            _ghostView.transform.position = _pointerPos;
            _ghostView.SetActive(!_store.Ghost.Empty);
            if (_ghostItemView != null) _ghostItemView.Item = context.Item;
        }

        private void Update()
        {
            if (_store == null || EventSystem.current == null) return;
            var pointer = Pointer.current;
            if (pointer == null) return;
            _eventData ??= new PointerEventData(EventSystem.current);

            _pointerPos = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame) OnDown();
            if (pointer.press.wasReleasedThisFrame) OnUp();

            if (!_store.Ghost.Empty && _ghostView != null) _ghostView.transform.position = _pointerPos;
            TryDragPick();
        }

        private void OnDown()
        {
            _pressed = true;
            _downPos = _pointerPos;
            _downContext.Clear();
            var ctx = ContextAtPointer();
            if (ctx?.Item != null) _downContext.Copy(ctx);
        }

        private void TryDragPick()
        {
            if (!_pressed || !_store.Ghost.Empty || _downContext.Empty) return;
            if ((_pointerPos - _downPos).sqrMagnitude < dragThreshold * dragThreshold) return;
            _store.Bus.Publish(new PickItem(CopyOf(_downContext)));
            _downContext.Clear();
        }

        private void OnUp()
        {
            _pressed = false;
            var ctx = ContextAtPointer();

            if (!_store.Ghost.Empty)
            {
                if (ctx != null) _store.Bus.Publish(new PlaceGhostItem(ctx));
                else
                {
                    var hit = InputUtil.RaycastUi(_eventData);
                    _store.Bus.Publish(new DropGhostItem { IsOverUi = hit.isValid, GameObject = hit.gameObject, ScreenPosition = hit.screenPosition });
                }
                _downContext.Clear();
                return;
            }

            // Released without dragging on the same item → tap.
            if (!_downContext.Empty && ctx?.Item == _downContext.Item)
                _store.Tap(CopyOf(_downContext));
            _downContext.Clear();
        }

        private static ItemContext CopyOf(IItemContext c)
        {
            var copy = new ItemContext();
            copy.Copy(c);
            return copy;
        }

        private IItemContext ContextAtPointer()
        {
            _eventData.position = _pointerPos;
            EventSystem.current.RaycastAll(_eventData, _results);
            // Only the top-most hit counts, so overlays (action sheet, popups) block the inventory beneath them.
            if (_results.Count == 0 || _results[0].gameObject == null) return null;
            return _results[0].gameObject.GetComponentInParent<IItemContext>();
        }
    }
}
