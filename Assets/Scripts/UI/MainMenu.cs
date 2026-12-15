using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace ToxicDepths.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] private Camera shopCamera;
        [SerializeField] private AudioSource hoverSound;
        [SerializeField] private AudioSource openSound;
        [SerializeField] private string gameScene = "SampleScene";
        [SerializeField] private string version = "v1.3.1";

        private enum Page { Home, Settings, Credits, Exit, Loading }
        private MenuView view;
        private Page page;
        private Quaternion restRotation;
        private float pan;
        private float speed;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (shopCamera != null) restRotation = shopCamera.transform.localRotation;
            GameSettings.ApplyAntiAliasing(shopCamera);
            view = new MenuView(gameObject.scene, false);
            view.Root.RegisterCallback<GeometryChangedEvent>(evt =>
                view.Root.EnableInClassList("narrow", evt.newRect.width < evt.newRect.height * 1.55f));
            view.Root.RegisterCallback<PointerOverEvent>(evt =>
            {
                if (evt.target is Button && hoverSound != null) hoverSound.Play();
            });
            MenuView.Label(view.Root, version, "version");
            Home();
        }

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (page == Page.Home) ConfirmExit();
                else if (page != Page.Loading) Home();
            }
            if (shopCamera == null) return;
            float target = page == Page.Settings ? -8f : 0f;
            // Keep the merchant in frame on narrower displays.
            target *= Mathf.InverseLerp(1.25f, 1.75f, shopCamera.aspect);
            pan = Mathf.SmoothDampAngle(pan, target, ref speed, 0.26f, Mathf.Infinity, Time.unscaledDeltaTime);
            shopCamera.transform.localRotation = restRotation * Quaternion.Euler(0f, pan, 0f);
        }

        private void Open(Page next)
        {
            if (page == Page.Settings) PlayerPrefs.Save();
            if (page != next && openSound != null) openSound.Play();
            page = next;
            view.Content.Clear();
        }

        private void Home()
        {
            Open(Page.Home);
            MenuView.Element(view.Content, "game-logo").pickingMode = PickingMode.Ignore;
            view.ActionButton("New game", () => StartCoroutine(LoadGame()), true).Focus();
            view.ActionButton("Settings", Settings);
            view.ActionButton("About us", Credits);
            view.ActionButton("Exit", ConfirmExit);
        }

        private void Settings()
        {
            Open(Page.Settings);
            new SettingsView(view.Content, false, () => GameSettings.ApplyAntiAliasing(shopCamera), Home);
        }

        private void Credits()
        {
            Open(Page.Credits);
            MenuView.Label(view.Content, "ABOUT US", "heading");
            MenuView.Label(view.Content, "Toxic Depths", "credit");
            MenuView.Label(view.Content, "A first-person mining adventure", "description");
            MenuView.Label(view.Content, "Developed by", "credit");
            MenuView.Label(view.Content, "Janick Wahl\nMichael Windhager", "description");
            view.ActionButton("Back", Home).Focus();
        }

        private void ConfirmExit()
        {
            Open(Page.Exit);
            MenuView.Label(view.Content, "EXIT GAME?", "heading");
            view.ActionButton("Cancel", Home, true).Focus();
            view.ActionButton("Exit to desktop", Quit);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator LoadGame()
        {
            Open(Page.Loading);
            MenuView.Label(view.Content, "LOADING", "heading");
            var bar = MenuView.Element(MenuView.Element(view.Content, "track"), "progress");
            yield return null;
            var operation = SceneManager.LoadSceneAsync(gameScene);
            while (!operation.isDone)
            {
                bar.style.width = Length.Percent(100f * Mathf.Clamp01(operation.progress / 0.9f));
                yield return null;
            }
        }

        private void OnDestroy()
        {
            if (page == Page.Settings) PlayerPrefs.Save();
            view?.Dispose();
        }
    }
}
