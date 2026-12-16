using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToxicDepths.Mining
{
    // All geometry is drawn separately from the deposit so none of it is copied to the pickup.
    internal sealed class MiningBurstEffects : IDisposable
    {
        private static readonly int Origin = Shader.PropertyToID("_Origin");
        private static readonly int Hit = Shader.PropertyToID("_Hit");
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private static readonly int Mode = Shader.PropertyToID("_Mode");
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly Material material;
        private readonly Material projection;
        private readonly MeshFilter[] parts;
        private readonly Mesh crystal;
        private readonly Light glow;
        private readonly Vector3 center;
        private readonly Vector3 impact;
        private readonly float radius;
        private readonly float floor;
        private readonly Matrix4x4 projectionPose;

        internal MiningBurstEffects(OreDeposit deposit, Bounds bounds, Vector3 hit, float radius,
            Color tint, Material material, Transform owner)
        {
            this.material = material;
            this.radius = radius;
            impact = hit;
            center = bounds.center;
            floor = bounds.min.y;
            parts = deposit != null ? deposit.GetComponentsInChildren<MeshFilter>() : Array.Empty<MeshFilter>();
            crystal = CreateCrystal();
            projection = new Material(material);
            projection.SetInt("_Cull", (int)CullMode.Front);
            projection.SetInt("_ZTest", (int)CompareFunction.Always);
            // The back faces enclose the entire ground projection, including the camera when in range.
            projectionPose = Matrix4x4.TRS(new Vector3(center.x, floor, center.z), Quaternion.identity,
                new Vector3(radius * 2.4f, 3f, radius * 2.4f));

            Color lightColor = tint.linear;
            lightColor /= Mathf.Max(0.01f, lightColor.maxColorComponent);
            properties.SetVector(Tint, lightColor);
            properties.SetVector(Origin, new Vector4(center.x, center.y, center.z, Mathf.Max(0.25f, bounds.size.y)));
            properties.SetVector(Hit, hit);
            if (!owner.TryGetComponent(out glow)) glow = owner.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = tint;
            glow.range = radius * 1.4f;
            glow.shadows = LightShadows.None;
            glow.intensity = 0f;
        }

        internal void DrawWarning(float charge)
        {
            glow.intensity = charge * charge * (4f + 1.4f * Mathf.Sin(charge * 25f));
            properties.SetVector(Phase, new Vector4(charge, -1f, radius, 1f));
            properties.SetFloat(Mode, 0f);
            foreach (var part in parts)
            {
                if (part == null || part.sharedMesh == null || !part.gameObject.activeInHierarchy) continue;
                for (int i = 0; i < part.sharedMesh.subMeshCount; i++)
                    Draw(material, part.sharedMesh, part.transform.localToWorldMatrix, i);
            }
            DrawGround();

            // Small chips fly off the impact point before the main fracture.
            for (int i = 0; i < 8; i++)
            {
                float t = charge - 0.08f - i * 0.085f;
                if (t <= 0f || t >= 0.32f) continue;
                Vector3 p = impact + Direction(i) * t + Vector3.up * (1.4f * t - 3f * t * t);
                DrawCrystal(p, Quaternion.Euler(i * 83f, t * 610f, 17f), Vector3.one * (0.045f * (1f - t / 0.32f)));
            }
        }

        internal void DrawBurst(float age, float cloudDuration)
        {
            float flash = 1f - Mathf.SmoothStep(0f, 1f, age / 0.17f);
            glow.intensity = 16f * flash + 1.5f * Mathf.Clamp01(1f - age / cloudDuration);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (age - cloudDuration) / 0.2f);
            if (fade <= 0f) return;
            properties.SetVector(Phase, new Vector4(1f, age, radius, fade));
            DrawGround();

            for (int i = 0; i < 22; i++)
            {
                Vector3 outward = Direction(i);
                float speed = 1.1f + i % 5 * 0.55f;
                float lift = 1.5f + i % 7 * 0.35f;
                float flight = Mathf.Min(age, (lift + Mathf.Sqrt(lift * lift + 19.62f * (center.y - floor))) / 9.81f);
                Vector3 p = center + outward * (flight * speed);
                p.y += flight * (lift - 4.905f * flight);
                float size = (0.035f + i % 4 * 0.025f) * fade;
                DrawCrystal(p, Quaternion.Euler(flight * 550f, i * 75f, i * 37f + flight * 380f),
                    new Vector3(size, size * 1.55f, size));

                if (flash <= 0f) continue;
                Vector3 ray = (outward + Vector3.up * (i % 6 * 0.36f - 0.3f)).normalized;
                DrawCrystal(center + ray * (0.25f + 9f * age), Quaternion.FromToRotation(Vector3.up, ray),
                    new Vector3(0.026f, 0.85f, 0.026f) * flash);
            }
        }

        private static Vector3 Direction(int i) => new Vector3(Mathf.Cos(i * 2.4f), 0f, Mathf.Sin(i * 2.4f));

        private void DrawGround()
        {
            properties.SetFloat(Mode, 1f);
            Draw(projection, crystal, projectionPose);
        }

        private void DrawCrystal(Vector3 position, Quaternion rotation, Vector3 size)
        {
            properties.SetFloat(Mode, 2f);
            Draw(material, crystal, Matrix4x4.TRS(position, rotation, size));
        }

        private void Draw(Material surface, Mesh mesh, Matrix4x4 pose, int subMesh = 0)
        {
            var render = new RenderParams(surface)
            {
                matProps = properties, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                worldBounds = new Bounds(center, Vector3.one * (radius * 3f))
            };
            Graphics.RenderMesh(render, mesh, subMesh, pose);
        }

        private static Mesh CreateCrystal()
        {
            var mesh = new Mesh
            {
                name = "Mining Shard",
                vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back },
                triangles = new[] { 0,3,2, 0,4,3, 0,5,4, 0,2,5, 1,2,3, 1,3,4, 1,4,5, 1,5,2 }
            };
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(projection);
            UnityEngine.Object.Destroy(crystal);
        }
    }
}
