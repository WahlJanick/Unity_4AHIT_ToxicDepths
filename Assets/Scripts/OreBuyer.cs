using UnityEngine;

namespace ToxicDepths
{
    [DisallowMultipleComponent]
    public sealed class OreBuyer : MonoBehaviour
    {
        [SerializeField] private FrogGreeting keeper;

        internal void Accept(ShredderShop seller, ShredderOutputPickup product, Vector3 from)
        {
            if (keeper == null || !keeper.TryEat(seller, product, from))
                seller.CreditProductSale(product.ItemKind);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isActiveAndEnabled && collision.rigidbody != null &&
                collision.rigidbody.TryGetComponent(out ShredderOutputPickup product))
                product.SellIfThrown(this);
        }
    }
}
