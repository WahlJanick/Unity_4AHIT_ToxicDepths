using UnityEngine;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Energy Bar")]
    [DisallowMultipleComponent]
    public sealed class EnergyBar : MonoBehaviour
    {
        [Header("Energy")]
        [Tooltip("0 is empty and 1 is full. PlayerVitals updates this value.")]
        [SerializeField, Range(0f, 1f)] private float normalizedValue = 1f;

        [SerializeField] private VitalBarScale gauge;

        public float NormalizedValue => normalizedValue;

        private void OnEnable() => Refresh();

        public void SetNormalizedValue(float value)
        {
            normalizedValue = Mathf.Clamp01(value);
            Refresh();
        }

        public void SetEnergy(float current, float maximum)
        {
            SetNormalizedValue(maximum > 0f ? current / maximum : 0f);
        }

        private void Refresh()
        {
            if (gauge != null && isActiveAndEnabled) gauge.SetLevel(normalizedValue);
        }

        private void OnValidate()
        {
            normalizedValue = Mathf.Clamp01(normalizedValue);
            if (Application.isPlaying) Refresh();
        }
    }
}
