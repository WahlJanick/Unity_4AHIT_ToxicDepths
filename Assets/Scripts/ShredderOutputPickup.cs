using UnityEngine;

namespace ToxicDepths
{
    [DisallowMultipleComponent]
    public sealed class ShredderOutputPickup : MonoBehaviour
    {
        public enum Kind { Emerald, Stone, Ruby }

        [SerializeField] private Kind itemKind;
        internal Kind ItemKind => itemKind;

        internal ShredderShop ThrownBy { private get; set; }

        internal void SellIfThrown(OreBuyer buyer)
        {
            if (ThrownBy != null && !ThrownBy.HasWon && TryCollect())
                buyer.Accept(ThrownBy, this, transform.position);
        }

        internal bool TryCollect()
        {
            if (!isActiveAndEnabled) return false;

            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
