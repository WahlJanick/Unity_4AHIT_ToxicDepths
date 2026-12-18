using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ToxicDepths.Mining
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class OreChunk : MonoBehaviour
    {
        private Rigidbody body;
        private MeshCollider[] hitboxes;
        private MeshRenderer[] visuals;
        private bool[] hiddenRenderStates;
        private MeshRenderer[] outlineRenderers;
        private Pose[] restVisualPoses;
        private Pose heldVisualAdjustment = Pose.identity;
        private Vector3 pickupPosition;
        private Quaternion pickupRotation;
        private bool pickupWasKinematic;
        private bool wasThrown;
        private bool isBeingFed;

        public bool IsHeld { get; private set; }
        public float ShredderSeconds { get; private set; } = 6f;
        internal ShredderOutputPickup.Kind OutputKind { get; private set; }
        public Sprite HotbarIcon { get; private set; }
        public Vector3 Size { get; private set; }
        internal Vector3 HeldSize { get; private set; }

        internal static void Spawn(OreDeposit deposit)
        {
            GameObject root = null;
            Bounds bounds = default;
            foreach (var renderer in deposit.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.TryGetComponent(out MeshFilter filter) ||
                    filter.sharedMesh == null) continue;

                if (root == null)
                {
                    root = new GameObject($"{deposit.ScanName} (Ore Chunk)");
                    SceneManager.MoveGameObjectToScene(root, deposit.gameObject.scene);
                    bounds = renderer.bounds;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                var part = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.layer = deposit.gameObject.layer;
                part.transform.SetParent(root.transform, false);
                part.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                part.transform.localScale = renderer.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;

                // Cook each solid separately so a rotated chunk rests on the ore, not on empty box corners.
                var hull = part.AddComponent<MeshCollider>();
                hull.convex = true;
                hull.sharedMesh = filter.sharedMesh;
            }

            if (root == null) return;

            // Keep the bounds center as the grip and throw origin.
            foreach (Transform part in root.transform)
                part.localPosition -= bounds.center;
            root.transform.position = bounds.center;
            root.layer = deposit.gameObject.layer;

            var chunk = root.AddComponent<OreChunk>();
            chunk.ShredderSeconds = deposit.ShredderSeconds;
            chunk.OutputKind = deposit.OutputKind;
            chunk.HotbarIcon = deposit.HotbarIcon;
            chunk.visuals = root.GetComponentsInChildren<MeshRenderer>();
            chunk.ConfigureHeldVisualPose(deposit);
            chunk.hitboxes = root.GetComponentsInChildren<MeshCollider>();
            chunk.Size = Vector3.Max(bounds.size, Vector3.one * 0.04f);
            chunk.body = root.GetComponent<Rigidbody>();
            chunk.body.mass = 25f;

            float lift = Mathf.Max(0.06f, bounds.extents.y * 0.3f);
            Vector3 preferred = bounds.center + Vector3.up * lift;
            if (chunk.TryFindClearSpawn(deposit.transform, preferred, out Vector3 position))
            {
                root.transform.position = position;
                chunk.body.position = position;
                chunk.body.interpolation = RigidbodyInterpolation.Interpolate;
                chunk.body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            else
            {
                // Keep the chunk at the deposit for pickup in spaces too tight for its hulls.
                chunk.body.isKinematic = true;
            }
        }

        private bool TryFindClearSpawn(Transform deposit, Vector3 preferred, out Vector3 position)
        {
            const int maxCorrections = 6;
            const float clearance = 0.02f;
            Vector3 halfSize = Size * 0.5f;
            float maxOffset = halfSize.magnitude + 0.5f;
            var nearby = new Collider[32];
            PhysicsScene physicsScene = gameObject.scene.GetPhysicsScene();
            Physics.SyncTransforms();
            position = preferred;

            for (int attempt = 0; attempt <= maxCorrections; attempt++)
            {
                int count = physicsScene.OverlapBox(position, halfSize, nearby, Quaternion.identity,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore);
                if (count == nearby.Length) return false;

                bool obstructed = false;
                float deepest = 0f;
                Vector3 correction = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    Collider obstacle = nearby[i];
                    if (obstacle.attachedRigidbody == body || obstacle.transform.IsChildOf(deposit) ||
                        Physics.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer)) continue;

                    // OverlapBox is only the broad phase. Test each child at the proposed root position.
                    foreach (var hull in hitboxes)
                    {
                        Transform part = hull.transform;
                        if (!Physics.ComputePenetration(hull, position + part.localPosition, part.localRotation,
                                obstacle, obstacle.transform.position, obstacle.transform.rotation,
                                out Vector3 direction, out float distance) || distance <= deepest) continue;

                        obstructed = true;
                        deepest = distance;
                        correction = direction * (distance + clearance);
                    }
                }

                if (!obstructed) return true;
                if (deepest <= 0f) return false;
                position += correction;
                if (position.y < transform.position.y ||
                    (position - preferred).sqrMagnitude > maxOffset * maxOffset) return false;
            }

            return false;
        }

        private void SetHitboxes(bool enabled)
        {
            foreach (var hull in hitboxes) hull.enabled = enabled;
        }

        internal bool TryPickUp()
        {
            if (!isActiveAndEnabled || IsHeld || isBeingFed) return false;

            pickupPosition = transform.position;
            pickupRotation = transform.rotation;
            pickupWasKinematic = body.isKinematic;
            IsHeld = true;
            wasThrown = false;
            if (!pickupWasKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            SetHitboxes(false);
            SetCarryAppearance(true);
            return true;
        }

        internal void SetOutline(Material material)
        {
            if (material != null && outlineRenderers == null)
            {
                outlineRenderers = new MeshRenderer[visuals.Length];
                for (int i = 0; i < visuals.Length; i++)
                {
                    var visual = visuals[i];
                    var mesh = visual.GetComponent<MeshFilter>().sharedMesh;
                    var outline = new GameObject("Ore Outline", typeof(MeshFilter), typeof(MeshRenderer));
                    outline.layer = visual.gameObject.layer;
                    outline.transform.SetParent(visual.transform, false);
                    outline.GetComponent<MeshFilter>().sharedMesh = mesh;

                    var renderer = outline.GetComponent<MeshRenderer>();
                    var materials = new Material[mesh.subMeshCount];
                    Array.Fill(materials, material);
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    outlineRenderers[i] = renderer;
                }
            }

            if (outlineRenderers == null) return;
            foreach (var renderer in outlineRenderers)
                renderer.enabled = material != null;
        }

        internal void SetCarryPose(Transform grip)
        {
            // The held mesh can have a custom pivot. Centre its visible volume between the palms.
            Vector3 shift = heldVisualAdjustment.position * transform.localScale.x;
            transform.SetPositionAndRotation(grip.position - grip.rotation * shift, grip.rotation);
        }

        internal void SetHeldModelVisible(bool visible)
        {
            if (visible)
            {
                if (hiddenRenderStates == null) return;
                for (int i = 0; i < visuals.Length; i++)
                    visuals[i].forceRenderingOff = hiddenRenderStates[i];
                hiddenRenderStates = null;
                return;
            }

            if (hiddenRenderStates != null) return;
            hiddenRenderStates = new bool[visuals.Length];
            for (int i = 0; i < visuals.Length; i++)
            {
                hiddenRenderStates[i] = visuals[i].forceRenderingOff;
                visuals[i].forceRenderingOff = true;
            }
        }

        internal bool TryThrow(Vector3 origin, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            // Move the held visual adjustment onto the body before restoring the mesh's local pose.
            position += rotation * heldVisualAdjustment.position;
            rotation *= heldVisualAdjustment.rotation;
            return TryReleaseThrow(origin, position, rotation, velocity, rotation * new Vector3(0.8f, 0.3f, 0.45f));
        }

        private bool TryReleaseThrow(Vector3 origin, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin)
        {
            Vector3 toChunk = position - origin;
            if (Physics.Raycast(origin, toChunk.normalized, toChunk.magnitude, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) ||
                Physics.CheckBox(position, Size * 0.5f, rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            Release(position, rotation, velocity, spin);
            wasThrown = true;
            return true;
        }

        internal bool TryBeginIntake(bool fromHand)
        {
            if (!isActiveAndEnabled || isBeingFed || (fromHand ? !IsHeld : IsHeld || !wasThrown))
                return false;

            isBeingFed = true;
            wasThrown = false;
            if (IsHeld)
            {
                Vector3 position = transform.TransformPoint(heldVisualAdjustment.position);
                Quaternion rotation = transform.rotation * heldVisualAdjustment.rotation;
                transform.SetPositionAndRotation(position, rotation);
            }

            IsHeld = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            SetHitboxes(false);
            SetHeldModelVisible(true);
            SetCarryAppearance(false);
            SetOutline(null);
            return true;
        }

        internal void ReturnToPickupSpot()
        {
            Release(pickupPosition, pickupRotation, Vector3.zero, Vector3.zero, pickupWasKinematic);
        }

        private void Release(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin,
            bool keepKinematic = false)
        {
            SetHeldModelVisible(true);
            IsHeld = false;
            // Keep the carried Transform and the physics pose in sync on the release frame.
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            SetCarryAppearance(false);
            SetHitboxes(true);
            if (!keepKinematic)
            {
                body.isKinematic = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearVelocity = velocity;
                body.angularVelocity = spin;
            }
        }

        private void ConfigureHeldVisualPose(OreDeposit deposit)
        {
            Transform anchor = visuals[0].transform;
            if (!deposit.TryGetHeldMeshPose(anchor.localPosition, out Pose heldPose)) return;

            // Apply the anchor's change to every part so the model stays together.
            Quaternion rotation = heldPose.rotation * Quaternion.Inverse(anchor.localRotation);
            heldVisualAdjustment = new Pose(heldPose.position - rotation * anchor.localPosition, rotation);
            restVisualPoses = new Pose[visuals.Length];
            for (int i = 0; i < visuals.Length; i++)
            {
                Transform part = visuals[i].transform;
                restVisualPoses[i] = new Pose(part.localPosition, part.localRotation);
            }
        }

        private void SetCarryAppearance(bool carrying)
        {
            // Only the kinematic, collider-free carried representation is fitted to arm span.
            // Size and all release collision checks use the original world dimensions.
            Vector3 size = Size;
            var rotation = Matrix4x4.Rotate(heldVisualAdjustment.rotation);
            for (int i = 0; i < 3; i++)
                size[i] = Mathf.Abs(rotation[i, 0]) * Size.x + Mathf.Abs(rotation[i, 1]) * Size.y +
                          Mathf.Abs(rotation[i, 2]) * Size.z;
            float scale = FirstPersonBody.HeldScale *
                          Mathf.Min(1f, 0.49f / Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            HeldSize = size * scale;
            transform.localScale = carrying ? Vector3.one * scale : Vector3.one;
            for (int i = 0; i < visuals.Length; i++)
            {
                var renderer = visuals[i];
                if (restVisualPoses == null) continue;

                Pose pose = restVisualPoses[i];
                if (carrying)
                    pose = pose.GetTransformedBy(heldVisualAdjustment);
                renderer.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
        }
    }
}
