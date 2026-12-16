using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToxicDepths.Mining
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class Dynamite : MonoBehaviour
    {
        [SerializeField] private GameObject model;
        [SerializeField] private Sprite hotbarIcon;
        [SerializeField] private Material burstMaterial;
        [SerializeField] private ParticleSystem smokePrefab;
        [SerializeField] private Material dustMaterial;
        [SerializeField, Min(0.1f)] private float countdown = 1.8f;
        [SerializeField, Min(0.1f)] private float radius = 4f;
        [SerializeField, Min(0f)] private float fullDamageRadius = 1.25f;

        private static readonly Color Amber = new Color(1f, 0.53f, 0.08f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private const float DustDuration = 0.65f;
        private MaterialPropertyBlock flash;
        private MeshRenderer visual;
        private Light glow;
        private Camera view;
        private float burstAt;
        private bool exploded;
        private MiningBurstEffects effects;

        internal Sprite HotbarIcon => hotbarIcon;

        // The held preview copies only the geometry. Only a thrown instance starts the timer.
        internal void ApplyModel(MeshFilter target, MeshRenderer renderer)
        {
            var source = model.GetComponentInChildren<MeshFilter>();
            target.sharedMesh = source.sharedMesh;
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            var bounds = target.sharedMesh.bounds;
            var rotation = Quaternion.Euler(-90f, 180f, 0f);
            float scale = 0.34f / Mathf.Max(0.0001f, bounds.size.z);
            target.transform.localScale = Vector3.one * scale;
            target.transform.SetLocalPositionAndRotation(
                Vector3.up * 0.035f - rotation * (bounds.center * scale), rotation);
        }

        private void Awake()
        {
            flash = new MaterialPropertyBlock();
            var child = new GameObject("Dynamite Model", typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(transform, false);
            visual = child.GetComponent<MeshRenderer>();
            ApplyModel(child.GetComponent<MeshFilter>(), visual);
            glow = gameObject.AddComponent<Light>();
            glow.color = Amber;
            glow.range = 1.8f;
            glow.shadows = LightShadows.None;
            burstAt = Time.time + countdown;
            view = Camera.main;
        }

        private void Update()
        {
            float age = Time.time - burstAt;
            if (!exploded && age < 0f)
            {
                float t = Mathf.Clamp01(1f + age / countdown);
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((t * 2f + t * t * 5f) * 2f * Mathf.PI), 3f);
                glow.intensity = 0.35f + pulse * (1.5f + t * 4f);
                flash.SetColor(BaseColor, Color.Lerp(Color.white, new Color(3f, 1.4f, 0.55f), pulse));
                visual.SetPropertyBlock(flash);
                return;
            }

            if (!exploded)
            {
                exploded = true;
                burstAt = Time.time;
                age = 0f;
                Explode();
            }
            effects?.DrawBurst(age, DustDuration);
        }

        private void Explode()
        {
            var body = GetComponent<Rigidbody>();
            var box = GetComponent<BoxCollider>();
            var bounds = box.bounds;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            box.enabled = false;
            visual.enabled = false;
            Vector3 center = bounds.center;
            DamageOres(center);
            if (burstMaterial != null)
                effects = new MiningBurstEffects(null, bounds, center, radius, Amber, burstMaterial, transform);
            else glow.enabled = false;
            if (smokePrefab != null) EmitDust(center);
            Destroy(gameObject, DustDuration + 0.2f);
        }

        private void DamageOres(Vector3 center)
        {
            // Resolve every surface before applying hits. Drops must not change this explosion.
            var hits = new Dictionary<OreDeposit, Vector3>();
            foreach (var collider in Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                var ore = collider.GetComponentInParent<OreDeposit>();
                if (ore == null || !ore.isActiveAndEnabled || ore.IsDepleted) continue;

                Vector3 point;
                if (collider is MeshCollider mesh && !mesh.convex)
                {
                    // Non-convex deposit meshes do not support Collider.ClosestPoint.
                    var ray = new Ray(center, collider.bounds.center - center);
                    point = collider.Raycast(ray, out var surface, radius)
                        ? surface.point : collider.bounds.ClosestPoint(center);
                }
                else point = collider.ClosestPoint(center);

                if (!hits.TryGetValue(ore, out var previous) ||
                    (point - center).sqrMagnitude < (previous - center).sqrMagnitude)
                    hits[ore] = point;
            }

            foreach (var pair in hits)
            {
                float distance = Vector3.Distance(center, pair.Value);
                float strength = distance <= fullDamageRadius ? 1f :
                    Mathf.InverseLerp(radius, fullDamageRadius, distance);
                pair.Key.ApplyBlast(strength, pair.Value);
            }
        }

        private void EmitDust(Vector3 center)
        {
            var dust = Instantiate(smokePrefab, center, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(dust.gameObject, gameObject.scene);
            dust.name = "Dynamite Dust";
            dust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (dustMaterial != null) dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMaterial;
            var main = dust.main;
            main.loop = false;
            main.duration = DustDuration;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, DustDuration);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.4f);
            var shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.radius = 0.24f;
            var emission = dust.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)36) });
            dust.Play(false);
            Destroy(dust.gameObject, DustDuration + 0.1f);
        }

        private void OnGUI()
        {
            if (exploded || view == null || Event.current.type != EventType.Repaint) return;
            var point = view.WorldToScreenPoint(transform.position + Vector3.up * 0.35f);
            if (point.z <= 0f || !view.pixelRect.Contains(point)) return;
            var rect = new Rect(point.x - 58f, Screen.height - point.y - 28f, 116f, 26f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.12f, 0.055f, 0.02f, 0.93f), 0f, 5f);
            float remaining = Mathf.Max(0f, burstAt - Time.time);
            float seconds = Mathf.Ceil(remaining * 10f) * 0.1f;
            GUI.Label(new Rect(rect.x + 8f, rect.y + 2f, 108f, 21f), $"ACHTUNG  {seconds:0.0} s");
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 3f, rect.width * remaining / countdown, 3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Amber, 0f, 1f);
        }

        private void OnDestroy() => effects?.Dispose();
    }
}
