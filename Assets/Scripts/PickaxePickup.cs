using ToxicDepths.Mining;
using UnityEngine;

namespace ToxicDepths
{
    [DisallowMultipleComponent]
    public sealed class PickaxePickup : MonoBehaviour
    {
        private int tier;

        internal void SetTier(int level, PickaxeTier variant)
        {
            tier = level;
            if (variant != null) variant.ApplyTo(GetComponentInChildren<MeshFilter>(true));
        }

        internal bool CanCollect(PlayerMining player) => isActiveAndEnabled && player != null &&
            !player.HasPickaxe && !player.IsCarryingOre;

        internal bool TryCollect(PlayerMining player)
        {
            if (!CanCollect(player) || !player.GivePickaxe(tier)) return false;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
