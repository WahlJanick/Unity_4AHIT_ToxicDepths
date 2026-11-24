using ToxicDepths.Mining;
using UnityEngine;

namespace ToxicDepths
{
    [DisallowMultipleComponent]
    public sealed class OreBuyer : MonoBehaviour
    {
        private void OnCollisionEnter(Collision collision)
        {
            if (isActiveAndEnabled && collision.rigidbody != null &&
                collision.rigidbody.TryGetComponent(out OreChunk ore))
                ore.SellIfThrown();
        }
    }
}
