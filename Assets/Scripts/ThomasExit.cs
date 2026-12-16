using ToxicDepths.Mining;
using ToxicDepths.UI;
using UnityEngine;

namespace ToxicDepths
{
    // Local +Z points into the exit. Only the trigger beyond the barrier ends the round.
    [DisallowMultipleComponent]
    public sealed class ThomasExit : MonoBehaviour, IConversation
    {
        [SerializeField] private GameObject lockedGate;
        [SerializeField] private GameObject openLights;
        [SerializeField] private ThomasEmotes thomas;

        private PlayerMovement player;
        private PlayerMining mining;
        private ShredderShop shop;
        private MarketView view;
        private bool talking;
        private bool hintVisible;
        private int displayedBalance;
        private float paidAt;

        internal void Bind(PlayerMovement listener, PlayerMining tools, ShredderShop wallet, MarketView market)
        {
            player = listener;
            mining = tools;
            shop = wallet;
            view = market;
            view.BindExit(Pay, Close);
        }

        private void LateUpdate()
        {
            if (shop == null || player == null) return;
            if (talking && shop.Balance != displayedBalance) RefreshDialogue();

            bool hint = player.CanUseTools && GameSettings.ShowHud &&
                (player.transform.position - transform.position).sqrMagnitude < 25f &&
                (shop.ExitPaid ? Time.time - paidAt < 3f :
                    mining.TryAim(out var hit) && hit.collider.GetComponentInParent<ThomasExit>() == this);
            SetHint(hint);
        }

        private void SetHint(bool visible)
        {
            if (hintVisible == visible) return;
            hintVisible = visible;
            view.SetExitHint(visible, shop != null && shop.ExitPaid);
        }

        public bool Show(Camera camera, PlayerMovement listener)
        {
            if (listener != player || shop == null || shop.ExitPaid || !shop.isActiveAndEnabled ||
                !listener.TryBeginConversation(this)) return false;

            talking = true;
            SetHint(false);
            RefreshDialogue();
            return true;
        }

        private void RefreshDialogue()
        {
            displayedBalance = shop.Balance;
            view.ShowExitDialogue(displayedBalance, shop.ExitFee);
        }

        private void Pay()
        {
            if (!talking || !shop.TryPayExit()) return;

            paidAt = Time.time;
            lockedGate.SetActive(false);
            openLights.SetActive(true);
            thomas.Celebrate();
            Close();
        }

        public void Close()
        {
            if (!talking) return;
            talking = false;
            view.HideExitDialogue();
            if (player != null) player.EndConversation(this);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (shop != null && shop.ExitPaid && player != null && other.gameObject == player.gameObject)
                shop.Escape();
        }

        private void OnDisable()
        {
            SetHint(false);
            Close();
        }
    }
}
