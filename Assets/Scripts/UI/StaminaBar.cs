using UnityEngine;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Stamina Bar")]
    [DisallowMultipleComponent]
    public sealed class StaminaBar : MonoBehaviour
    {
        [Header("Stamina")]
        [Tooltip("0 is empty and 1 is full base stamina. PlayerVitals updates this value.")]
        [SerializeField, Range(0f, 1f)] private float normalizedValue = 1f;

        [SerializeField] private VitalBarScale gauge;
        private float capacity = 1f;
        private bool exhausted;

        public float NormalizedValue => normalizedValue;

        private void OnEnable() => Refresh();

        public void SetNormalizedValue(float value)
        {
            capacity = 1f;
            exhausted = false;
            normalizedValue = Mathf.Clamp01(value);
            Refresh();
        }

        public void SetStamina(float current, float maximum)
        {
            SetNormalizedValue(maximum > 0f ? current / maximum : 0f);
        }

        internal void SetStamina(float current, float baseMax, float available, bool recovering)
        {
            normalizedValue = Mathf.Clamp01(current / baseMax);
            capacity = Mathf.Clamp01(available / baseMax);
            exhausted = recovering;
            Refresh();
        }

        private void Refresh()
        {
            if (gauge != null && isActiveAndEnabled) gauge.SetLevel(normalizedValue, capacity, exhausted);
        }

        private void OnValidate()
        {
            normalizedValue = Mathf.Clamp01(normalizedValue);
            if (Application.isPlaying) Refresh();
        }
    }
}
