using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace ToxicDepths.Mining
{
    [AddComponentMenu("Toxic Depths/Mining/Ore Deposit")]
    [DisallowMultipleComponent]
    public sealed class OreDeposit : MonoBehaviour
    {
        [SerializeField] private string oreName = "Smaragd";
        [SerializeField] private Sprite hotbarIcon;
        [SerializeField, Min(1)] private int hitsToBreak = 4;
        [SerializeField] private UnityEvent onDepleted = new UnityEvent();

        [SerializeField] private bool alignToFloorOnStart;

        [Header("Poison Cloud")]
        [SerializeField] private ParticleSystem poisonSmoke;
        [SerializeField] private Material poisonSmokeMaterial;
        [SerializeField] private Material poisonBurstMaterial;
        [SerializeField, Min(0.1f)] private float poisonWarningDuration = 0.6f;

        [Header("Processing")]
        [Tooltip("Processing time for each chunk in the standard shredder. Faster models shorten this time.")]
        [SerializeField, Min(0.1f)] private float shredderSeconds = 6f;

        [SerializeField] private ShredderOutputPickup.Kind outputKind;

        [Header("Held Model")]
        [SerializeField] private bool overrideHeldMeshPose;
        [SerializeField] private float heldMeshHeight;
        [SerializeField] private Vector3 heldMeshEuler;

        private int hitsTaken;
        private float feedbackTime;
        private Quaternion restRotation;

        public string OreName => oreName;
        internal ShredderOutputPickup.Kind OutputKind => outputKind;
        public Sprite HotbarIcon => hotbarIcon;
        public float ShredderSeconds => Mathf.Max(0.1f, shredderSeconds);
        public int RemainingHits => Mathf.Max(0, hitsToBreak - hitsTaken);
        public bool IsDepleted => RemainingHits == 0;
        internal bool ReleasesPoison => poisonSmoke != null;
        internal bool WasScanned { get; private set; }
        internal void MarkScanned() => WasScanned = true;
        internal string ScanName => oreName switch { "Smaragd" => "Emerald", "Rubin" => "Ruby", _ => oreName };
        internal static event UnityAction<OreDeposit> Available;

        private void OnEnable() => Available?.Invoke(this);

        internal bool TryGetHeldMeshPose(Vector3 meshPosition, out Pose pose)
        {
            pose = default;
            if (!overrideHeldMeshPose) return false;

            meshPosition.y = heldMeshHeight;
            pose = new Pose(meshPosition, Quaternion.Euler(heldMeshEuler));
            return true;
        }

        private void Awake()
        {
            restRotation = transform.localRotation;
        }

        private void Start()
        {
            if (!alignToFloorOnStart) return;
            var filter = GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;

            var lowest = new Vector3(0f, float.PositiveInfinity, 0f);
            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 point = filter.transform.TransformPoint(vertex);
                if (point.y < lowest.y) lowest = point;
            }
            if (float.IsInfinity(lowest.y)) return;

            Physics.SyncTransforms();
            var hits = new RaycastHit[8];
            Vector3 origin = lowest + 0.75f * Vector3.up;
            int count = gameObject.scene.GetPhysicsScene().Raycast(origin, Vector3.down, hits, 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float floor = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.normal.y < 0.6f || hit.rigidbody != null ||
                    hit.collider.GetComponentInParent<OreDeposit>() != null) continue;
                floor = Mathf.Max(floor, hit.point.y);
            }
            if (!float.IsNegativeInfinity(floor))
            {
                transform.position += (floor - lowest.y - 0.015f) * Vector3.up;
                Physics.SyncTransforms();
            }
        }

        // True only on the hit that depletes this node, so the chunk only drops once.
        public bool ApplyHit(int damage) => ApplyHit(damage, transform.position);

        internal void ApplyBlast(float strength, Vector3 hitPoint)
        {
            if (strength <= 0f) return;
            int damage = strength >= 1f ? RemainingHits :
                Mathf.Max(1, Mathf.CeilToInt((hitsToBreak - 1) * strength));
            ApplyHit(damage, hitPoint);
        }

        internal bool ApplyHit(int damage, Vector3 hitPoint)
        {
            if (!isActiveAndEnabled || IsDepleted || damage <= 0) return false;
            hitsTaken += Mathf.Min(RemainingHits, damage);
            if (!IsDepleted)
            {
                feedbackTime = 0.18f;
                return false;
            }

            transform.localRotation = restRotation;
            feedbackTime = 0f;
            if (ReleasesPoison)
                PoisonCloud.Spawn(this, hitPoint, poisonSmoke, poisonSmokeMaterial, poisonBurstMaterial, poisonWarningDuration);
            else FinishMining();
            return true;
        }

        internal void FinishMining()
        {
            OreChunk.Spawn(this);
            gameObject.SetActive(false);
            onDepleted.Invoke();
        }

        private void Update()
        {
            if (feedbackTime <= 0f) return;
            feedbackTime = Mathf.Max(0f, feedbackTime - Time.deltaTime);
            float strength = feedbackTime / 0.18f;
            float shake = Mathf.Sin((1f - strength) * Mathf.PI * 6f) * strength;
            transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, shake * 1.5f);
        }

        private void OnDisable()
        {
            if (feedbackTime > 0f) transform.localRotation = restRotation;
            feedbackTime = 0f;
        }
    }
}
