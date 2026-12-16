using ToxicDepths.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ToxicDepths
{
    [AddComponentMenu("Toxic Depths/Player Vitals")]
    [DisallowMultipleComponent]
    public sealed class PlayerVitals : MonoBehaviour
    {
        private const float LowEnergyThreshold = 0.30f;
        private const float MaxEnergyVignetteIntensity = 0.8f;

        [Header("Stamina")]
        [SerializeField, Min(0.01f)] private float maxStamina = 100f;
        [SerializeField, Min(0f)] private float sprintDrainPerSecond = 20f;
        [SerializeField, Min(0f)] private float staminaRegenerationPerSecond = 30f;
        [SerializeField, Min(0f)] private float staminaRegenerationDelay = 0.8f;
        [Tooltip("After exhaustion, sprinting resumes at this fraction of the current maximum stamina.")]
        [SerializeField, Range(0.01f, 1f)] private float sprintRecoveryFraction = 0.2f;

        [Header("Energy")]
        [SerializeField, Min(0.01f)] private float maxEnergy = 100f;
        [Tooltip("Energy lost per stamina point spent. Energy does not regenerate on its own.")]
        [SerializeField, Min(0f)] private float energyPerStamina = 0.05f;
        [Tooltip("Remaining maximum stamina at zero energy. The limit scales linearly with energy.")]
        [SerializeField, Range(0.01f, 1f)] private float minimumStaminaFraction = 0.7f;

        [Header("Poison")]
        [SerializeField, Min(0f)] private float poisonBurstEnergy = 4f;
        [SerializeField, Min(0f)] private float poisonEnergyPerSecond = 16f;

        [Header("Display")]
        [SerializeField] private StaminaBar staminaBar;
        [SerializeField] private EnergyBar energyBar;

        private PlayerVitalsState state;
        private Volume poisonVolume;
        private Volume energyVolume;
        private Vignette energyVignette;
        private PlayerVitalsState State => state ??= new PlayerVitalsState(
            maxStamina, maxEnergy, minimumStaminaFraction, sprintDrainPerSecond,
            staminaRegenerationPerSecond, staminaRegenerationDelay,
            GameSettings.Hardcore ? energyPerStamina * 1.25f : energyPerStamina,
            sprintRecoveryFraction);

        public float Stamina => State.Stamina;
        public float MaxStamina => State.MaxStamina;
        public float Energy => State.Energy;
        public float MaxEnergy => State.MaxEnergy;
        public bool IsSprinting { get; private set; }
        public bool IsPoisoned => State.IsPoisoned;
        public bool IsDefeated { get; private set; }

        private bool statusEffects;
        private float poisonDrain;

        private void Start()
        {
            ApplyStatusEffectPreference();
            poisonDrain = poisonEnergyPerSecond * (GameSettings.Hardcore ? 1.5f : 1f);
            RefreshBars();
        }

        internal void ApplyStatusEffectPreference()
        {
            statusEffects = GameSettings.StatusEffects;
            if (statusEffects) return;
            if (poisonVolume != null) poisonVolume.weight = 0f;
            if (!IsDefeated && energyVolume != null) energyVolume.weight = 0f;
        }

        private void Update()
        {
            if (!IsDefeated && IsPoisoned)
            {
                State.TickPoison(Time.deltaTime, poisonDrain);
                RefreshBars();
                CheckDefeat();
            }

            if (!statusEffects && !IsDefeated) return;

            if (IsPoisoned && statusEffects && poisonVolume == null)
                poisonVolume = CreateVignetteVolume("Poison Vignette", new Color(0.16f, 0.85f, 0.10f), 0.52f, 100f);
            if (poisonVolume != null)
                poisonVolume.weight = Mathf.MoveTowards(poisonVolume.weight, IsPoisoned ? 1f : 0f, 6f * Time.deltaTime);

            float energyFraction = Energy / MaxEnergy;
            float darkness = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LowEnergyThreshold, 0f, energyFraction));
            if (darkness > 0f && energyVolume == null)
            {
                energyVolume = CreateVignetteVolume("Low Energy Vignette", Color.black, MaxEnergyVignetteIntensity, 101f);
                energyVolume.sharedProfile.TryGet(out energyVignette);
            }
            if (energyVolume == null) return;

            float step = IsDefeated ? Time.unscaledDeltaTime : Time.deltaTime;
            energyVolume.weight = Mathf.MoveTowards(energyVolume.weight, darkness, 4f * step);
            if (IsDefeated)
                energyVignette.intensity.value = Mathf.MoveTowards(energyVignette.intensity.value, 1f, 0.35f * step);
        }

        private void OnDisable()
        {
            StopSprint();
            if (poisonVolume != null) poisonVolume.weight = 0f;
            if (energyVolume != null) energyVolume.weight = 0f;
        }

        private void OnDestroy()
        {
            DestroyVignetteVolume(poisonVolume);
            DestroyVignetteVolume(energyVolume);
        }

        internal void RefreshPoison(float duration, bool burst = false)
        {
            if (!isActiveAndEnabled || IsDefeated) return;

            State.RefreshPoison(duration);
            if (burst)
            {
                State.DrainEnergy(poisonBurstEnergy);
                RefreshBars();
                CheckDefeat();
            }
        }

        private Volume CreateVignetteVolume(string name, Color tint, float intensity, float priority)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var vignette = profile.Add<Vignette>();
            vignette.color.Override(tint);
            vignette.intensity.Override(intensity);
            vignette.smoothness.Override(0.45f);

            var effect = new GameObject(name);
            effect.transform.SetParent(transform, false);
            var volume = effect.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static void DestroyVignetteVolume(Volume volume)
        {
            if (volume == null) return;
            var profile = volume.sharedProfile;
            if (profile.TryGet(out Vignette vignette)) Destroy(vignette);
            Destroy(profile);
            Destroy(volume.gameObject);
        }

        public float UpdateSprint(bool wantsToSprint, float deltaTime)
        {
            if (IsDefeated) return 0f;

            float fraction = State.TickSprint(wantsToSprint, deltaTime);
            IsSprinting = fraction > 0f;
            RefreshBars();
            CheckDefeat();
            return IsDefeated ? 0f : fraction;
        }

        public void StopSprint() => IsSprinting = false;

        public bool TrySpendStamina(float amount)
        {
            if (IsDefeated) return false;

            bool spent = State.TrySpendStamina(amount);
            RefreshBars();
            CheckDefeat();
            return spent;
        }

        // Future consumables can call this with an energy amount, e.g. RestoreEnergy(25f).
        public void RestoreEnergy(float amount)
        {
            if (IsDefeated) return;

            State.RestoreEnergy(amount);
            RefreshBars();
        }

        private void CheckDefeat()
        {
            if (Energy > 0f) return;

            IsDefeated = true;
            StopSprint();
            if (TryGetComponent(out PlayerMovement movement)) movement.Collapse();
        }

        private void RefreshBars()
        {
            // Use the original capacity so the energy penalty stays visible in the stamina bar.
            float staminaFraction = State.Stamina / State.BaseMaxStamina;
            if (staminaBar != null && !Mathf.Approximately(staminaBar.NormalizedValue, staminaFraction))
                staminaBar.SetStamina(State.Stamina, State.BaseMaxStamina);
            float energyFraction = State.Energy / State.MaxEnergy;
            if (energyBar != null && !Mathf.Approximately(energyBar.NormalizedValue, energyFraction))
                energyBar.SetEnergy(State.Energy, State.MaxEnergy);
        }
    }
}
