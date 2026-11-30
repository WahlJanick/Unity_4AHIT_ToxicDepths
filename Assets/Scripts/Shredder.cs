using System.Collections.Generic;
using ToxicDepths.Mining;
using UnityEngine;

namespace ToxicDepths
{
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class Shredder : MonoBehaviour
    {
        internal static readonly IReadOnlyList<(string Name, float DurationMultiplier, int Price)> Models =
            new (string, float, int)[] { ("Standard", 1f, 0), ("Schnell", 0.45f, 2), ("Turbo", 0.225f, 4) };

        private const float IntakeApproachSeconds = 0.32f;
        private const float IntakePullSeconds = 0.43f;
        private const float IntakeDuration = IntakeApproachSeconds + IntakePullSeconds;
        private const float HoverScale = 0.52f;
        private const float EjectionDuration = 0.28f;
        private const float EjectionLipDistance = 0.23f;
        private const float EjectionTravel = 0.49f;

        [SerializeField] private Transform outlet;
        [SerializeField] private Transform animatedModel;
        [SerializeField] private Rigidbody emeraldPrefab;
        [SerializeField] private Rigidbody stonePrefab;
        [SerializeField] private Rigidbody rubyPrefab;
        [SerializeField, Min(0f)] private float throatDepth = 0.5f;

        [Header("Dismantling")]
        [SerializeField, Min(1)] private int hitsToDismantle = 3;
        [SerializeField] private bool isPacked;

        private readonly struct IncomingOre
        {
            public readonly OreChunk Chunk;
            public readonly Vector3 Start;
            public readonly Quaternion Rotation;
            public readonly Vector3 Scale;
            public readonly float HoverHeight;
            public readonly float StartedAt;

            public IncomingOre(OreChunk chunk, float hoverHeight)
            {
                Chunk = chunk;
                Start = chunk.transform.localPosition;
                Rotation = chunk.transform.localRotation;
                Scale = chunk.transform.localScale;
                HoverHeight = hoverHeight;
                StartedAt = Time.time;
            }
        }

        private readonly List<IncomingOre> incomingOre = new();
        private BoxCollider intake;
        private Pose restPose;
        private readonly Queue<(float Duration, ShredderOutputPickup.Kind Gem)> pendingBatches = new();
        private bool upgradedMotor;
        private float currentCycleSeconds;
        private float readyAt;
        private int gemsToEject;
        private ShredderOutputPickup.Kind gemToEject;
        private int stonesToEject;
        private float nextEjectionAt;
        private Rigidbody ejectingPiece;
        private Collider ejectionCollider;
        private Vector3 ejectionScale;
        private float ejectionStartedAt;
        private float ejectionSideOffset;
        private float ejectionYaw;
        private bool ejectingGem;
        private int dismantleHits;
        private float hitFeedbackTime;
        private MeshRenderer[] outlineRenderers;

        internal int ModelIndex { get; private set; }
        internal GameObject Root => outlet != null && outlet.parent != null ? outlet.parent.gameObject : gameObject;
        private bool HasOutput => ejectingPiece != null || gemsToEject + stonesToEject > 0;
        private bool IsIdle => incomingOre.Count == 0 && !IsProcessing && !HasOutput && pendingBatches.Count == 0;
        internal bool CanPickUp => isPacked && isActiveAndEnabled && IsIdle;
        private bool CanAcceptOre => !isPacked && isActiveAndEnabled && intake != null && intake.enabled &&
            outlet != null && emeraldPrefab != null && stonePrefab != null &&
            (!Root.TryGetComponent(out Rigidbody body) || body.isKinematic);
        internal bool IsProcessing => currentCycleSeconds > 0f;
        internal float SecondsRemaining => IsProcessing ? Mathf.Max(0f, readyAt - Time.time) : 0f;
        internal float Progress => IsProcessing && currentCycleSeconds > 0f
            ? Mathf.Clamp01(1f - SecondsRemaining / currentCycleSeconds)
            : 0f;

        internal Rigidbody GetOutputPrefab(ShredderOutputPickup.Kind kind) =>
            kind switch
            {
                ShredderOutputPickup.Kind.Emerald => emeraldPrefab,
                ShredderOutputPickup.Kind.Ruby => rubyPrefab,
                _ => stonePrefab
            };

        internal static Shredder Find(Collider collider)
        {
            if (collider == null) return null;
            var machine = collider.GetComponentInParent<Shredder>();
            if (machine == null && collider.attachedRigidbody != null)
                machine = collider.attachedRigidbody.GetComponentInChildren<Shredder>();
            return machine != null ? machine : collider.GetComponentInChildren<Shredder>();
        }

        internal void ConfigureModel(int index, bool upgradeMotor = false)
        {
            ModelIndex = index;
            if (upgradeMotor) UpgradeMotor();
        }

        internal void UpgradeMotor()
        {
            if (upgradedMotor) return;
            upgradedMotor = true;
            if (!IsProcessing) return;

            // Keep the progress already made on the ore currently in the machine.
            readyAt = Time.time + SecondsRemaining * 0.5f;
            currentCycleSeconds *= 0.5f;
        }

        internal void SetOutline(Material material)
        {
            bool visible = material != null && CanPickUp;
            if (visible && outlineRenderers == null)
            {
                var created = new List<MeshRenderer>();
                foreach (var visual in Root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!visual.enabled || !visual.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                        continue;
                    var mesh = filter.sharedMesh;
                    var outline = new GameObject("Shredder Outline", typeof(MeshFilter), typeof(MeshRenderer));
                    outline.layer = visual.gameObject.layer;
                    outline.transform.SetParent(visual.transform, false);
                    outline.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = outline.GetComponent<MeshRenderer>();
                    var materials = new Material[mesh.subMeshCount];
                    System.Array.Fill(materials, material);
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    created.Add(renderer);
                }
                outlineRenderers = created.ToArray();
            }

            if (outlineRenderers == null) return;
            foreach (var renderer in outlineRenderers)
                if (renderer != null) renderer.enabled = visible;
        }

        internal bool ApplyPickaxeHit(int damage)
        {
            if (!isActiveAndEnabled || isPacked || !IsIdle || damage <= 0) return false;
            int remaining = Mathf.Max(1, hitsToDismantle) - dismantleHits;
            dismantleHits += Mathf.Min(damage, remaining);
            hitFeedbackTime = 0.18f;
            return dismantleHits >= Mathf.Max(1, hitsToDismantle) && PackForPickup();
        }

        internal bool PackForPickup()
        {
            if (!isActiveAndEnabled || isPacked || !IsIdle) return false;
            hitFeedbackTime = 0f;
            RestoreModel();
            var root = Root;
            var box = root.GetComponent<BoxCollider>();
            if (box == null) return false;

            isPacked = true;
            if (intake != null) intake.enabled = false;
            var body = root.GetComponent<Rigidbody>();
            if (body == null) body = root.AddComponent<Rigidbody>();
            body.mass = 25f;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return true;
        }

        private void Awake()
        {
            intake = GetComponent<BoxCollider>();
            if (animatedModel != null)
                restPose = new Pose(animatedModel.localPosition, animatedModel.localRotation);
        }

        internal bool TryFeed(OreChunk ore) => TryAcceptOre(ore, fromHand: true);

        private void OnTriggerEnter(Collider other) => TryCatchThrownOre(other);
        private void OnTriggerStay(Collider other) => TryCatchThrownOre(other);

        private void TryCatchThrownOre(Collider other)
        {
            if (!CanAcceptOre) return;
            Rigidbody body = other.attachedRigidbody;
            if (body == null || body.isKinematic || Vector3.Dot(body.linearVelocity, transform.up) > 0.15f ||
                !body.TryGetComponent(out OreChunk ore)) return;

            // A thrown chunk can overhang the rim as long as its center is inside the mouth.
            Vector3 center = transform.InverseTransformPoint(body.worldCenterOfMass);
            if (center.y < -0.04f ||
                Mathf.Abs(center.x - intake.center.x) > intake.size.x * 0.5f ||
                Mathf.Abs(center.z - intake.center.z) > intake.size.z * 0.5f) return;

            TryAcceptOre(ore, fromHand: false);
        }

        private bool TryAcceptOre(OreChunk ore, bool fromHand)
        {
            if (!CanAcceptOre || ore == null || GetOutputPrefab(ore.OutputKind) == null || !ore.TryBeginIntake(fromHand))
                return false;

            float size = ore.Size.magnitude / Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
            ore.transform.SetParent(transform, true);
            float hoverHeight = Mathf.Max(0.28f, size * (0.5f * HoverScale) + 0.08f);
            incomingOre.Add(new IncomingOre(ore, hoverHeight));
            return true;
        }

        private void UpdateIntake()
        {
            for (int i = 0; i < incomingOre.Count;)
            {
                IncomingOre motion = incomingOre[i];
                OreChunk chunk = motion.Chunk;
                if (chunk == null)
                {
                    incomingOre.RemoveAt(i);
                    continue;
                }

                float elapsed = Time.time - motion.StartedAt;
                if (elapsed >= IntakeDuration)
                {
                    EnqueueOre(chunk.ShredderSeconds, chunk.OutputKind);
                    Destroy(chunk.gameObject);
                    incomingOre.RemoveAt(i);
                    continue;
                }

                float approach = Mathf.Clamp01(elapsed / IntakeApproachSeconds);
                float descent = Mathf.Clamp01((elapsed - IntakeApproachSeconds) / IntakePullSeconds);
                Vector3 rim = new Vector3(intake.center.x, 0f, intake.center.z);
                Vector3 hover = rim + Vector3.up * motion.HoverHeight;
                // Lift clear of the lip first, then center the chunk before descending into the throat.
                float across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, approach));
                Vector3 position = Vector3.Lerp(motion.Start, hover, across);
                position.y = Mathf.Lerp(motion.Start.y, hover.y, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, approach * 1.6f)));
                position = Vector3.Lerp(position, rim - Vector3.up * throatDepth, descent * descent);
                float scale = Mathf.Lerp(1f, HoverScale, approach) * Mathf.Lerp(1f, 0.04f, descent);
                Quaternion spin = Quaternion.AngleAxis(110f * elapsed / IntakeDuration, Vector3.up);
                chunk.transform.SetLocalPositionAndRotation(position, spin * motion.Rotation);
                chunk.transform.localScale = motion.Scale * scale;
                i++;
            }
        }

        private void EnqueueOre(float standardSeconds, ShredderOutputPickup.Kind gem)
        {
            float duration = Mathf.Max(0.1f, standardSeconds) * Models[ModelIndex].DurationMultiplier;
            pendingBatches.Enqueue((duration, gem));
        }

        private void StartNextCycle()
        {
            hitFeedbackTime = 0f;
            currentCycleSeconds = pendingBatches.Peek().Duration * (upgradedMotor ? 0.5f : 1f);
            readyAt = Time.time + currentCycleSeconds;
        }

        private void Update()
        {
            UpdateIntake();
            if (IsProcessing)
            {
                float remaining = readyAt - Time.time;
                if (remaining > 0f)
                {
                    ShakeModel(remaining);
                }
                else
                {
                    RestoreModel();
                    currentCycleSeconds = 0f;
                    gemsToEject = Random.Range(1, 3);
                    stonesToEject = Random.Range(1, 4);
                    gemToEject = pendingBatches.Dequeue().Gem;
                }
            }
            else UpdateHitFeedback(Time.deltaTime);

            if (ejectingPiece != null) UpdateEjection();
            else if (HasOutput && Time.time >= nextEjectionAt) BeginEjection();

            if (!IsProcessing && !HasOutput && pendingBatches.Count > 0) StartNextCycle();
        }

        private void UpdateHitFeedback(float deltaTime)
        {
            if (hitFeedbackTime <= 0f) return;
            hitFeedbackTime = Mathf.Max(0f, hitFeedbackTime - deltaTime);
            if (animatedModel == null) return;
            float strength = hitFeedbackTime / 0.18f;
            float shake = Mathf.Sin((1f - strength) * Mathf.PI * 6f) * strength;
            animatedModel.localRotation = restPose.rotation * Quaternion.Euler(0f, 0f, shake * 1.5f);
        }

        private void ShakeModel(float remaining)
        {
            if (animatedModel == null) return;

            float elapsed = currentCycleSeconds - remaining;
            float strength = Mathf.Clamp01(Mathf.Min(elapsed, remaining) * 16f);
            float phase = elapsed * 11f * (2f * Mathf.PI);
            float sway = Mathf.Sin(phase);
            Vector3 offset = new Vector3(sway * 0.03f, (1f - Mathf.Cos(phase)) * 0.006f,
                Mathf.Sin(phase * 1.3f) * 0.01f);
            Quaternion tilt = Quaternion.Euler(0f, 0f, -sway * 1.5f * strength);
            animatedModel.SetLocalPositionAndRotation(restPose.position + offset * strength, tilt * restPose.rotation);
        }

        private void RestoreModel()
        {
            if (animatedModel != null)
                animatedModel.SetLocalPositionAndRotation(restPose.position, restPose.rotation);
        }

        private void OnDisable()
        {
            hitFeedbackTime = 0f;
            SetOutline(null);
            RestoreModel();
        }

        private void BeginEjection()
        {
            ejectingGem = Random.Range(0, gemsToEject + stonesToEject) < gemsToEject;
            if (ejectingGem) gemsToEject--;
            else stonesToEject--;

            Rigidbody prefab = ejectingGem ? GetOutputPrefab(gemToEject) : stonePrefab;
            ejectingPiece = Instantiate(prefab, outlet, false);
            ejectionCollider = ejectingPiece.GetComponent<Collider>();
            if (ejectionCollider != null) ejectionCollider.enabled = false;
            ejectingPiece.interpolation = RigidbodyInterpolation.None;
            ejectingPiece.collisionDetectionMode = CollisionDetectionMode.Discrete;
            ejectingPiece.isKinematic = true;

            ejectionScale = ejectingPiece.transform.localScale;
            ejectionStartedAt = Time.time;
            ejectionSideOffset = Random.Range(-0.07f, 0.07f);
            ejectionYaw = Random.Range(-150f, 150f);
            UpdateEjection();
        }

        private void UpdateEjection()
        {
            float progress = Mathf.Clamp01((Time.time - ejectionStartedAt) / EjectionDuration);
            float distance = EjectionTravel * progress * progress * (2f - progress);
            float atLip = Mathf.InverseLerp(0f, EjectionLipDistance, distance);
            float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EjectionLipDistance, EjectionTravel, distance));
            // Keep the piece small at the slot and let it expand once the housing is behind it.
            float scale = Mathf.Lerp(Mathf.Lerp(0.06f, 0.32f, atLip), 1f, outside);
            float stretch = 0.12f * Mathf.Sin(outside * Mathf.PI);
            Transform piece = ejectingPiece.transform;
            piece.SetLocalPositionAndRotation(new Vector3(ejectionSideOffset * outside, 0.07f * outside, distance),
                Quaternion.Euler(0f, ejectionYaw * progress, 0f));
            piece.localScale = Vector3.Scale(ejectionScale, new Vector3(1f - stretch, 1f - stretch, 1f + stretch)) * scale;

            if (progress >= 1f) ReleaseEjectedPiece();
        }

        private void ReleaseEjectedPiece()
        {
            var piece = ejectingPiece;
            piece.transform.localScale = ejectionScale;
            piece.transform.SetParent(null, true);
            piece.position = piece.transform.position;
            piece.rotation = piece.transform.rotation;
            if (ejectionCollider != null) ejectionCollider.enabled = true;
            piece.isKinematic = false;
            piece.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            piece.interpolation = RigidbodyInterpolation.Interpolate;

            Vector3 velocity = outlet.forward * Random.Range(2.35f, 2.85f) +
                outlet.up * Random.Range(0.5f, 0.85f) + outlet.right * Random.Range(-0.7f, 0.7f);
            if (!ejectingGem)
            {
                // A clear upward kick in world Y, even when the outlet points down a slope.
                velocity.y = Random.Range(2.2f, 3f);
                piece.linearDamping = 0f;
            }

            piece.linearVelocity = velocity;
            piece.angularVelocity = outlet.right * Random.Range(2.5f, 4.5f) +
                outlet.forward * Random.Range(-2f, 2f);
            ejectingPiece = null;
            ejectionCollider = null;
            nextEjectionAt = Time.time + Random.Range(0.06f, 0.1f);
        }
    }
}
