using UnityEngine;

namespace ToxicDepths
{
    [DisallowMultipleComponent]
    public sealed class OreBuyer : MonoBehaviour
    {
        [SerializeField] private FrogGreeting keeper;

        internal void Accept(ShredderShop seller, ShredderOutputPickup product, Vector3 from)
        {
            seller.CreditProductSale(product.ItemKind);
            if (keeper != null) keeper.Eat(product, from);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isActiveAndEnabled && collision.rigidbody != null &&
                collision.rigidbody.TryGetComponent(out ShredderOutputPickup product))
                product.SellIfThrown(this);
        }
    }
}
