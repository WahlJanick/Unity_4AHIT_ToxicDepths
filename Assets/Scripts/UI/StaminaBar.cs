using MagicPigGames;
using UnityEngine;
using UnityEngine.UI;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Stamina Bar")]
    [DisallowMultipleComponent]
    public sealed class StaminaBar : MonoBehaviour
    {
        [Header("Stamina")]
        [Tooltip("0 is empty and 1 is full base stamina. PlayerVitals updates this value.")]
        [SerializeField, Range(0f, 1f)] private float normalizedValue = 1f;

        [Header("Color")]
        [Tooltip("Sets the fill color. The bubbles use a lighter shade of the same color.")]
        [SerializeField] private Color fillColor = new Color(0.3f, 0.78f, 1f, 1f);

        [Header("References")]
        [SerializeField] private VerticalProgressBar progressBar;
        [SerializeField] private Graphic fillImage;
        [SerializeField] private Graphic detailImage;

        public float NormalizedValue => normalizedValue;

        private void OnEnable()
        {
            ApplyColor();
            ApplyValue();
        }

        public void SetNormalizedValue(float value)
        {
            normalizedValue = Mathf.Clamp01(value);
            if (isActiveAndEnabled) ApplyValue();
        }

        public void SetStamina(float current, float maximum)
        {
            SetNormalizedValue(maximum > 0f ? current / maximum : 0f);
        }

        private void ApplyValue()
        {
            if (progressBar != null) progressBar.SetProgress(normalizedValue);
        }

        private void ApplyColor()
        {
            if (fillImage != null) fillImage.color = fillColor;
            if (detailImage == null) return;

            Color highlights = Color.Lerp(fillColor, Color.white, 0.3f);
            highlights.a = fillColor.a;
            detailImage.color = highlights;
        }

        private void OnValidate()
        {
            normalizedValue = Mathf.Clamp01(normalizedValue);
            ApplyColor();
            if (Application.isPlaying && isActiveAndEnabled) ApplyValue();
        }
    }
}
