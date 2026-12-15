using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToxicDepths.Mining
{
    internal sealed class OreScanEffects : IDisposable
    {
        private static readonly int Sweep = Shader.PropertyToID("_Sweep");
        private static readonly int Opacity = Shader.PropertyToID("_Opacity");
        private static readonly int ScanRange = Shader.PropertyToID("_ScanRange");
        private static readonly int Aperture = Shader.PropertyToID("_Aperture");
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly Color ToxicOutline = new Color(0.22f, 0.72f, 0.36f);
        private static readonly Color NeutralOutline = Color.white;
        private static readonly Color EnhancedBlue = new Color(0.10f, 0.62f, 1f);
        private const float EnhancedLensWidth = 0.056f;
        internal static float EnhancedBeamWidth(float distance) => EnhancedLensWidth + distance * 0.76f;
        internal bool Enhanced { get; set; }
        private readonly Dictionary<Mesh, Mesh> meshes = new Dictionary<Mesh, Mesh>();
        private readonly Dictionary<OreDeposit, List<(MeshRenderer renderer, Mesh mesh)>> targets =
            new Dictionary<OreDeposit, List<(MeshRenderer renderer, Mesh mesh)>>();
        private readonly MaterialPropertyBlock oreProperties = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock beamProperties = new MaterialPropertyBlock();
        private readonly Camera camera;
        private readonly Material wireframe;
        private readonly Material beamMaterial;
        private readonly Mesh beam;

        internal OreScanEffects(Camera camera, Material wireframe, Material beamMaterial)
        {
            this.camera = camera;
            this.wireframe = wireframe;
            this.beamMaterial = beamMaterial;
            beam = CreateBeamMesh();
        }

        private static Mesh CreateBeamMesh()
        {
            const int sides = 4;
            const float cornerRadius = 0.7071068f;
            var vertices = new Vector3[sides * 2 + 2];
            var triangles = new int[sides * 12];
            int nearCenter = sides * 2;
            int farCenter = nearCenter + 1;
            vertices[farCenter] = Vector3.forward;

            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * (2f * Mathf.PI / sides);
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                var rim = new Vector3(x * cornerRadius, y * cornerRadius, 0f);
                int far = i + sides;
                vertices[i] = rim;
                vertices[far] = rim + Vector3.forward;

                int next = (i + 1) % sides;
                int farNext = next + sides;
                int index = i * 12;
                triangles[index] = i;
                triangles[index + 1] = next;
                triangles[index + 2] = far;
                triangles[index + 3] = next;
                triangles[index + 4] = farNext;
                triangles[index + 5] = far;
                triangles[index + 6] = nearCenter;
                triangles[index + 7] = next;
                triangles[index + 8] = i;
                triangles[index + 9] = farCenter;
                triangles[index + 10] = far;
                triangles[index + 11] = farNext;
            }

            var mesh = new Mesh { name = "Scanner beam volume", vertices = vertices, triangles = triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void Prepare(OreDeposit ore)
        {
            if (targets.ContainsKey(ore)) return;

            var parts = new List<(MeshRenderer renderer, Mesh mesh)>();
            foreach (var renderer in ore.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                Mesh original = filter.sharedMesh;
                if (!meshes.TryGetValue(original, out Mesh overlay))
                {
                    overlay = BarycentricWireframeUtility.CreateBarycentricMesh(original);
                    meshes.Add(original, overlay);
                }
                if (overlay != null) parts.Add((renderer, overlay));
            }
            targets.Add(ore, parts);
        }

        internal void DrawScanned()
        {
            foreach (var ore in targets.Keys)
            {
                if (ore == null || !ore.isActiveAndEnabled || ore.IsDepleted || !ore.WasScanned)
                    continue;
                DrawOre(ore, 1f, 0.24f, 0f, ore.ReleasesPoison ? ToxicOutline : NeutralOutline);
            }
        }

        internal void DrawOre(OreDeposit ore, float progress, float opacity, float flash, Color? tint = null)
        {
            if (opacity <= 0f) return;
            if (!targets.TryGetValue(ore, out var parts) || parts.Count == 0) return;

            float bottom = float.PositiveInfinity;
            float top = float.NegativeInfinity;
            foreach (var (renderer, _) in parts)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Bounds bounds = renderer.bounds;
                bottom = Mathf.Min(bottom, bounds.min.y);
                top = Mathf.Max(top, bounds.max.y);
            }
            if (top <= bottom) return;

            oreProperties.SetVector(Sweep, new Vector4(bottom, 1f / (top - bottom), progress, flash));
            oreProperties.SetFloat(Opacity, opacity);
            oreProperties.SetColor(Tint, tint ?? (Enhanced ? EnhancedBlue : wireframe.GetColor(Tint)));
            foreach (var (renderer, mesh) in parts)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                var render = new RenderParams(wireframe)
                {
                    camera = camera, layer = renderer.gameObject.layer, matProps = oreProperties,
                    worldBounds = renderer.bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
                };
                Graphics.RenderMesh(render, mesh, 0, renderer.localToWorldMatrix);
            }
        }

        internal void DrawBeam(Vector3 origin, Vector3 end, float opacity, float maxRange, float extension)
        {
            if (opacity <= 0f) return;
            Vector3 direction = end - origin;
            float distance = direction.magnitude;
            float length = Mathf.Min(distance, maxRange) * extension;
            if (length < 0.04f || Vector3.Dot(end - camera.transform.position, camera.transform.forward) <=
                Vector3.Dot(origin - camera.transform.position, camera.transform.forward)) return;
            end = origin + direction * (length / distance);

            beamProperties.SetFloat(Opacity, opacity);
            beamProperties.SetFloat(ScanRange, maxRange);
            if (Enhanced) beamProperties.SetColor(Tint, EnhancedBlue);
            float width = Enhanced ? EnhancedBeamWidth(length) : Mathf.Clamp(length * 0.19f, 0.12f, 0.82f);
            // The beam widens in the cave, but its source stays inside the scanner lens.
            float lensWidth = Enhanced ? EnhancedLensWidth : 0.043f;
            beamProperties.SetFloat(Aperture, lensWidth / width);
            var render = new RenderParams(beamMaterial)
            {
                camera = camera, matProps = beamProperties,
                worldBounds = new Bounds((origin + end) * 0.5f, Vector3.one * (length + width)),
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
            };
            var pose = Matrix4x4.TRS(origin, Quaternion.LookRotation(direction, camera.transform.up),
                new Vector3(width, width, length));
            Graphics.RenderMesh(render, beam, 0, pose);
        }

        public void Dispose()
        {
            foreach (var mesh in meshes.Values)
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(beam);
            targets.Clear();
            meshes.Clear();
        }
    }
}
