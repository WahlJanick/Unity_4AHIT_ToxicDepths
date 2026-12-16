using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToxicDepths.UI
{
    [DisallowMultipleComponent]
    internal sealed class PlayerDefeat : MonoBehaviour
    {
        private const float FallDuration = 0.75f;
        private const float BlackoutStart = 0.10f;
        private const float BlackoutEnd = 1.10f;
        private const float RevealStart = BlackoutEnd + 0.16f;
        private const float RevealEnd = RevealStart + 0.50f;

        private CharacterController controller;
        private Transform view;
        private Vector3 startPosition;
        private Vector3 endPosition;
        private Quaternion startRotation;
        private Quaternion endRotation;
        private float elapsed;
        private float fallSpeed;
        private float previousTimeScale;
        private bool paused;
        private bool loading;
        private Texture2D blackoutMask;
        private GUIStyle title;
        private GUIStyle action;

        internal void Begin(Camera camera, CharacterController playerController)
        {
            controller = playerController;
            if (camera == null) return;

            view = camera.transform;
            startPosition = view.localPosition;
            endPosition = startPosition + new Vector3(0.25f, -1.08f, 0f);
            startRotation = view.localRotation;
            endRotation = startRotation * Quaternion.Euler(10f, 0f, 76f);
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            float step = Mathf.Min(deltaTime, Mathf.Max(0f, FallDuration - elapsed));
            elapsed = Mathf.Min(RevealEnd, elapsed + deltaTime);
            if (paused) return;

            float fall = Mathf.SmoothStep(0f, 1f, elapsed / FallDuration);
            if (controller != null && controller.enabled && !controller.isGrounded)
            {
                fallSpeed += 20f * step;
                controller.Move(Vector3.down * (fallSpeed * step));
            }

            if (view != null)
                view.SetLocalPositionAndRotation(Vector3.Lerp(startPosition, endPosition, fall),
                    Quaternion.Slerp(startRotation, endRotation, fall));

            if (elapsed < FallDuration) return;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            paused = true;
        }

        private void OnGUI()
        {
            if (elapsed <= BlackoutStart) return;

            GUI.depth = -100;
            DrawBlackout(new Rect(0, 0, Screen.width, Screen.height));

            float reveal = Ease(RevealStart, RevealEnd, elapsed);
            if (reveal <= 0f || loading) return;

            title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            action ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
            title.fontSize = Mathf.Clamp(Screen.height / 12, 40, 84);
            var titleColor = ToxicTheme.Text;
            titleColor.a = reveal;
            title.normal.textColor = titleColor;

            float center = Screen.height * 0.48f;
            float width = Mathf.Min(240f, Screen.width * 0.8f);
            float left = (Screen.width - width) * 0.5f;
            GUI.Label(new Rect(0, center - 100f, Screen.width, 100f), "YOU LOSE", title);

            if (DrawAction(new Rect(left, center + 20f, width, 44f), "Respawn", ToxicTheme.Surface, ToxicTheme.Text, reveal))
                LoadScene(gameObject.scene.path);
            else if (DrawAction(new Rect(left, center + 74f, width, 38f), "Leave To Main Menu", ToxicTheme.Surface, ToxicTheme.Text, reveal))
                LoadScene("MainMenu");
        }

        private void DrawBlackout(Rect screen)
        {
            if (Event.current.type != EventType.Repaint) return;

            if (elapsed < BlackoutEnd)
            {
                if (blackoutMask == null) blackoutMask = CreateBlackoutMask();

                float closure = Ease(BlackoutStart, BlackoutEnd, elapsed);
                float span = 1f / Mathf.Lerp(1.65f, 0.10f, closure);
                float aspect = screen.width / Mathf.Max(1f, screen.height);
                var uv = new Rect(0.5f - span * aspect * 0.5f, 0.5f - span * 0.5f, span * aspect, span);

                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Ease(BlackoutStart, BlackoutStart + 0.35f, elapsed));
                GUI.DrawTextureWithTexCoords(screen, blackoutMask, uv);
                GUI.color = previous;
            }

            float darkCenter = Ease(BlackoutEnd - 0.28f, BlackoutEnd, elapsed);
            GUI.DrawTexture(screen, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0f, darkCenter), 0f, 0f);
        }

        private static Texture2D CreateBlackoutMask()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                byte alpha = (byte)Mathf.RoundToInt(Ease(0.20f, 1f, point.magnitude) * 255f);
                pixels[y * size + x] = new Color32(0, 0, 0, alpha);
            }

            var mask = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Defeat Vignette", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            mask.SetPixels32(pixels);
            mask.Apply(false, true);
            return mask;
        }

        private static float Ease(float from, float to, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));

        private bool DrawAction(Rect rect, string text, Color fill, Color foreground, float reveal)
        {
            if (rect.Contains(Event.current.mousePosition)) fill = Color.Lerp(fill, Color.white, 0.16f);
            Color border = ToxicTheme.Accent;
            border.a = reveal * 0.75f;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, border, 0f, 0f);
            fill.a = reveal;
            var inset = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            GUI.DrawTexture(inset, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, 0f);
            foreground.a = reveal;
            action.normal.textColor = foreground;
            GUI.Label(rect, text, action);
            return reveal >= 1f && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void LoadScene(string scene)
        {
            loading = true;
            SceneManager.LoadScene(scene);
            ReleasePause();
        }

        private void OnDestroy()
        {
            if (blackoutMask != null) Destroy(blackoutMask);
            ReleasePause();
        }

        private void ReleasePause()
        {
            if (!paused) return;
            Time.timeScale = previousTimeScale;
            paused = false;
        }
    }
}
