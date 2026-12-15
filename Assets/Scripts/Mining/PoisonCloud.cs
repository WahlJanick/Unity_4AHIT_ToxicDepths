using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToxicDepths.Mining
{
    [DisallowMultipleComponent]
    public sealed class PoisonCloud : MonoBehaviour
    {
        private const float Radius = 3f;
        private const float CloudDuration = 0.8f;
        private const float PoisonDuration = 1.5f;

        private OreDeposit source;
        private ParticleSystem smoke;
        private MiningBurstEffects effects;
        private PlayerVitals[] players;
        private float warningDuration;
        private float burstTime;
        private bool vented;
        private bool exploded;

        internal static void Spawn(OreDeposit deposit, Vector3 hitPoint, ParticleSystem prefab,
            Material smokeMaterial, Material burstMaterial, float warningDuration)
        {
            warningDuration = Mathf.Max(0.1f, warningDuration);
            var collider = deposit.GetComponentInChildren<Collider>();
            Bounds bounds = collider != null ? collider.bounds : new Bounds(deposit.transform.position, Vector3.one);
            var smoke = Instantiate(prefab, bounds.center, Quaternion.identity);
            smoke.name = "Poison Cloud";
            SceneManager.MoveGameObjectToScene(smoke.gameObject, deposit.gameObject.scene);
            if (smokeMaterial != null)
                smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;

            // Emit the warning wisps and the expanding cloud explicitly on the same timeline.
            smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = warningDuration + CloudDuration;
            main.loop = false;
            var emission = smoke.emission;
            emission.enabled = false;
            var shape = smoke.shape;
            shape.enabled = false;
            smoke.Play(false);

            var cloud = smoke.gameObject.AddComponent<PoisonCloud>();
            cloud.smoke = smoke;
            cloud.source = deposit;
            cloud.warningDuration = warningDuration;
            cloud.burstTime = Time.time + warningDuration;
            if (burstMaterial != null)
            {
                Color tint = smokeMaterial != null ? smokeMaterial.GetColor("_BaseColor") : Color.green;
                cloud.effects = new MiningBurstEffects(deposit, bounds, hitPoint, Radius, tint, burstMaterial, smoke.transform);
            }
        }

        // Check the player's position after movement has run for this frame.
        private void LateUpdate()
        {
            float age = Time.time - burstTime;
            bool firstBurstFrame = !exploded;
            if (firstBurstFrame)
            {
                if (source == null || !source.isActiveAndEnabled)
                {
                    Destroy(gameObject);
                    return;
                }

                float charge = Mathf.Clamp01(1f + age / warningDuration);
                if (!vented && charge >= 0.3f)
                {
                    vented = true;
                    EmitSmoke(14, true);
                }
                if (age < 0f)
                {
                    effects?.DrawWarning(charge);
                    return;
                }

                exploded = true;
                burstTime = Time.time;
                age = 0f;
                source.FinishMining();
                EmitSmoke(52, false);
                players = FindObjectsByType<PlayerVitals>();
                Destroy(gameObject, CloudDuration + 0.2f);
            }

            // Only the first frame of the burst applies instant damage. The lingering gas
            // can still poison someone who walks back into it.
            if (age < CloudDuration && Time.deltaTime > 0f)
            {
                foreach (var player in players)
                {
                    if (player == null || player.gameObject.scene != gameObject.scene) continue;
                    Vector3 offset = player.transform.position - transform.position;
                    if (Mathf.Abs(offset.y) < Radius && offset.x * offset.x + offset.z * offset.z <= Radius * Radius)
                        player.RefreshPoison(PoisonDuration, firstBurstFrame);
                }
            }
            effects?.DrawBurst(age, CloudDuration);
        }

        private void EmitSmoke(int count, bool warning)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.4f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float distance = warning ? 0.55f : Radius * Mathf.Sqrt((i + 0.5f) / count) * 0.64f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = transform.position + radial * distance + Vector3.up * (warning ? -0.22f : 0.1f),
                    velocity = radial * (warning ? 1.45f : 0.75f) + Vector3.up * Random.Range(0.35f, 1.15f),
                    startSize = warning ? 0.85f : Random.Range(1.6f, 2.6f),
                    startLifetime = warning ? warningDuration * 0.82f : Random.Range(0.62f, CloudDuration),
                    startColor = new Color(1f, 1f, 1f, warning ? 0.58f : 1f)
                };
                smoke.Emit(particle, 1);
            }
        }

        private void OnDestroy() => effects?.Dispose();
    }
}
