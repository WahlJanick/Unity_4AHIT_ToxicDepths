using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ToxicDepths.UI
{
    internal sealed class SettingsView
    {
        private readonly VisualElement body = new();
        private readonly Action onChange;
        private readonly bool paused;
        private Button selectedTab;
        private VisualElement pickupHints;

        internal SettingsView(VisualElement parent, bool paused, Action onChange, Action back)
        {
            this.paused = paused;
            this.onChange = onChange;
            var card = MenuView.Element(parent, "settings");
            MenuView.Label(card, "SETTINGS", "heading");
            var tabs = MenuView.Element(card, "tabs");
            var first = Tab(tabs, "Game", Game);
            Tab(tabs, "Video", Video);
            Tab(tabs, "Mouse", Mouse);
            Tab(tabs, "Controls", Controls);
            body.AddToClassList("settings-body");
            card.Add(body);
            var footer = MenuView.Element(card, "settings-footer");
            MenuView.Button(footer, "Back", "back", back);
            MenuView.Label(footer, "Changes save automatically", "note");
            Select(first, Game);
        }

        private Button Tab(VisualElement tabs, string name, Action build)
        {
            var tab = MenuView.Button(tabs, name, "tab", null);
            tab.clicked += () => Select(tab, build);
            return tab;
        }

        private void Select(Button tab, Action build)
        {
            selectedTab?.RemoveFromClassList("selected");
            selectedTab = tab;
            tab.AddToClassList("selected");
            body.Clear();
            build();
            tab.Focus();
        }

        private void Game()
        {
            Slider("Master volume", GameSettings.MasterVolumeKey, 0, 100,
                GameSettings.MasterVolume, 100, v => $"{v}%");
            Choice("Difficulty", "HardCoreDifficulty", GameSettings.Hardcore ? 1 : 0, "Normal", "Hardcore");
            MenuView.Label(body, paused
                ? "Difficulty changes on respawn. Hardcore increases energy loss from sprinting and poison."
                : "Hardcore increases energy loss from sprinting by 25% and poison by 50%.", "note");
            Toggle("Show HUD", "ShowHUD", GameSettings.ShowHud);
            pickupHints = Toggle("Pickup hints", "ToolTips", GameSettings.ShowTooltips);
            pickupHints.SetEnabled(GameSettings.ShowHud);
            Toggle("Status vignettes", "CameraEffects", GameSettings.StatusEffects);
        }

        private void Video()
        {
            Toggle("Fullscreen", GameSettings.FullScreenKey, Application.isEditor ? GameSettings.FullScreen : Screen.fullScreen);
            Toggle("VSync", GameSettings.VSyncKey, GameSettings.VSync);
            Choice("Texture quality", "Textures", GameSettings.TextureQuality, "Low", "Medium", "High");
            Choice("Anti-aliasing", GameSettings.AntiAliasingKey, GameSettings.AntiAliasing, "Off", "FXAA", "SMAA");
            Slider("Field of view", GameSettings.FieldOfViewKey, (int)GameSettings.MinFieldOfView,
                (int)GameSettings.MaxFieldOfView, GameSettings.FieldOfView, 1, v => $"{v}°");
            MenuView.Label(body, "Field of view applies to the first-person camera.", "note");
        }

        private void Mouse()
        {
            Slider("Horizontal sensitivity", "XSensitivity", 5, 100,
                GameSettings.Sensitivity("XSensitivity"), 10, v => $"{v / 10f:0.0}");
            Slider("Vertical sensitivity", "YSensitivity", 5, 100,
                GameSettings.Sensitivity("YSensitivity"), 10, v => $"{v / 10f:0.0}");
            Toggle("Invert vertical look", "Inverted", GameSettings.Inverted);
            MenuView.Label(body, "Higher sensitivity turns the camera faster.", "note");
        }

        private void Controls()
        {
            Key("Move", "W A S D");
            Key("Jump / Sprint", "Space / Shift");
            Key("Look", "Mouse");
            Key("Mine or scan", "Left click");
            Key("Place item", "Right click");
            Key("Interact / Market", "E / B");
            Key("Throw · hold to charge", "Q");
            Key("Select slot", "1–8 / Wheel");
            Key("Pause or go back", "Esc");
        }

        private void Key(string name, string binding)
        {
            var line = MenuView.Element(body, "key-row");
            MenuView.Label(line, name, "caption");
            MenuView.Label(line, binding, "key");
        }

        private VisualElement Row(string label)
        {
            var row = MenuView.Element(body, "setting-row");
            MenuView.Label(row, label, "caption");
            return row;
        }

        private VisualElement Toggle(string label, string key, bool enabled) =>
            Choice(label, key, enabled ? 1 : 0, "Off", "On");

        private VisualElement Choice(string label, string key, int index, params string[] choices)
        {
            var row = Row(label);
            var group = MenuView.Element(row, "choices");
            for (int i = 0; i < choices.Length; i++)
            {
                int value = i;
                var button = MenuView.Button(group, choices[i], "option", () =>
                {
                    if (index == value) return;
                    group[index].RemoveFromClassList("selected");
                    index = value;
                    group[index].AddToClassList("selected");
                    GameSettings.SetChoice(key, value);
                    if (key == "ShowHUD") pickupHints.SetEnabled(GameSettings.ShowHud);
                    onChange();
                });
                button.EnableInClassList("selected", i == index);
            }
            return row;
        }

        private void Slider(string label, string key, int min, int max, float current, int scale, Func<int, string> format)
        {
            var row = Row(label);
            var slider = new SliderInt(min, max) { name = key };
            slider.SetValueWithoutNotify(Mathf.RoundToInt(current * scale));
            row.Add(slider);
            var readout = MenuView.Label(row, format(slider.value), "readout");
            slider.RegisterValueChangedCallback(change =>
            {
                readout.text = format(change.newValue);
                PlayerPrefs.SetFloat(key, (float)change.newValue / scale);
                if (key == GameSettings.MasterVolumeKey) AudioListener.volume = GameSettings.MasterVolume;
                else onChange();
            });
        }
    }
}
