using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ToxicDepths.UI
{
    internal sealed class PauseMenu
    {
        private readonly MenuView view;
        private readonly Action resume;
        private readonly Action<string> loadScene;
        private readonly Action applyPlayerSettings;
        private readonly string currentScene;
        private bool showingSettings;

        internal PauseMenu(Scene scene, Action resume, Action<string> loadScene, Action applyPlayerSettings)
        {
            this.resume = resume;
            this.loadScene = loadScene;
            this.applyPlayerSettings = applyPlayerSettings;
            currentScene = scene.path;
            view = new MenuView(scene, true);
            SetVisible(false);
        }

        internal void SetVisible(bool visible)
        {
            view.Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) ShowActions();
        }

        internal void Back()
        {
            if (showingSettings)
            {
                PlayerPrefs.Save();
                ShowActions();
            }
            else resume();
        }

        private void ShowActions()
        {
            showingSettings = false;
            view.Content.Clear();
            MenuView.Label(view.Content, "PAUSED", "heading");
            view.ActionButton("Resume", resume, true).Focus();
            view.ActionButton("Respawn", () => loadScene(currentScene));
            view.ActionButton("Settings", ShowSettings);
            view.ActionButton("Main menu", () => loadScene("MainMenu"));
        }

        private void ShowSettings()
        {
            showingSettings = true;
            view.Content.Clear();
            new SettingsView(view.Content, true, applyPlayerSettings, Back);
        }

        internal void Dispose() => view.Dispose();
    }
}
