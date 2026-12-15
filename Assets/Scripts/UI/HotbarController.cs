using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Hotbar Controller")]
    [DisallowMultipleComponent]
    public sealed class HotbarController : MonoBehaviour
    {
        public const int SlotCount = 9;

        [Serializable]
        public sealed class Slot
        {
            public Sprite icon;
            [Min(0)] public int count;
        }

        [Header("Hotbar Slots")]
        [SerializeField] private Slot[] slots = new Slot[SlotCount];
        [SerializeField, Range(0, SlotCount - 1)] private int selectedIndex;
        [Header("Display")]
        [SerializeField] private HotbarSlotUI[] slotViews = new HotbarSlotUI[SlotCount];
        [Header("Selection")]
        [SerializeField] private UnityEvent<int> onSelectionChanged = new UnityEvent<int>();

        // Keep item indices stable when their visible hotbar positions change.
        private readonly int[] itemBySlot = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };

        public int SelectedIndex => selectedIndex;
        internal int SelectedItem => itemBySlot[selectedIndex];
        public bool SelectionLocked { get; private set; }
        private Sprite carriedIcon;
        public UnityEvent<int> OnSelectionChanged => onSelectionChanged;

        private void OnEnable()
        {
            EnsureSlots();
            // Older scene instances may still have the original eight view references.
            if (slotViews[SlotCount - 1] == null)
            {
                var views = GetComponentsInChildren<HotbarSlotUI>(true);
                if (views.Length == SlotCount) slotViews = views;
            }
            Refresh(true);
        }

        private void Update()
        {
            // Same control state as the FPS player: no selection while paused or in a menu.
            if (SelectionLocked || !Application.isFocused || Time.timeScale <= 0f ||
                Cursor.lockState != CursorLockMode.Locked) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) { SelectSlot(0); return; }
                if (keyboard.digit2Key.wasPressedThisFrame) { SelectSlot(1); return; }
                if (keyboard.digit3Key.wasPressedThisFrame) { SelectSlot(2); return; }
                if (keyboard.digit4Key.wasPressedThisFrame) { SelectSlot(3); return; }
                if (keyboard.digit5Key.wasPressedThisFrame) { SelectSlot(4); return; }
                if (keyboard.digit6Key.wasPressedThisFrame) { SelectSlot(5); return; }
                if (keyboard.digit7Key.wasPressedThisFrame) { SelectSlot(6); return; }
                if (keyboard.digit8Key.wasPressedThisFrame) { SelectSlot(7); return; }
                if (keyboard.digit9Key.wasPressedThisFrame) { SelectSlot(8); return; }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                SelectSlot((selectedIndex + (scroll > 0f ? -1 : 1) + SlotCount) % SlotCount);
        }

        public void SelectSlot(int index)
        {
            if (SelectionLocked || index < 0 || index >= SlotCount || index == selectedIndex) return;
            selectedIndex = index;
            Refresh(false);
            onSelectionChanged.Invoke(selectedIndex);
        }

        public void SetSlot(int index, Sprite icon, int count = 1)
        {
            if (index < 0 || index >= SlotCount) return;
            EnsureSlots();
            slots[index].icon = icon;
            slots[index].count = Mathf.Max(0, count);
            Refresh(false);
        }

        internal void SelectItem(int index) => SelectSlot(Array.IndexOf(itemBySlot, index));

        internal void PlaceItemInFreeSlot(int index, Sprite icon)
        {
            EnsureSlots();
            int currentSlot = Array.IndexOf(itemBySlot, index);
            // Keep the consumable slot available even after the last stick was used.
            bool IsFree(int item) => item != ShredderShop.DynamiteItem && slots[item].count == 0;
            int freeSlot = IsFree(SelectedItem) ? selectedIndex : Array.FindIndex(itemBySlot, IsFree);
            if (freeSlot >= 0)
            {
                itemBySlot[currentSlot] = itemBySlot[freeSlot];
                itemBySlot[freeSlot] = index;
            }

            SetSlot(index, icon);
            SelectItem(index);
        }

        public void SetCarriedItem(Sprite icon, bool carrying)
        {
            SelectionLocked = carrying;
            carriedIcon = icon;
            Refresh(false);
        }

        private void Refresh(bool immediate)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slotViews[i] == null) continue;
                bool carried = SelectionLocked && i == selectedIndex;
                Slot item = slots[itemBySlot[i]];
                bool showQuantity = !carried && itemBySlot[i] == ShredderShop.DynamiteItem;
                slotViews[i].SetContent(i + 1, carried ? carriedIcon : item.icon, carried ? 1 : item.count, showQuantity);
                slotViews[i].SetSelected(i == selectedIndex, immediate);
            }
        }

        private void EnsureSlots()
        {
            if (slots == null) slots = new Slot[SlotCount];
            if (slotViews == null) slotViews = new HotbarSlotUI[SlotCount];
            if (slots.Length != SlotCount) Array.Resize(ref slots, SlotCount);
            if (slotViews.Length != SlotCount) Array.Resize(ref slotViews, SlotCount);
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == null) slots[i] = new Slot();
                slots[i].count = Mathf.Max(0, slots[i].count);
            }
        }

        private void OnValidate()
        {
            EnsureSlots();
            selectedIndex = Mathf.Clamp(selectedIndex, 0, SlotCount - 1);
            Refresh(true);
        }
    }
}
