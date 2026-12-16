using System.Collections.Generic;
using UnityEngine;

namespace ToxicDepths.UI
{
    internal sealed class OreScanHUD
    {
        private static Color Panel => new Color(ToxicTheme.Surface.r, ToxicTheme.Surface.g, ToxicTheme.Surface.b, 0.92f);
        private static Color Green => ToxicTheme.Accent;
        private static readonly Color Blue = new Color(0.32f, 0.78f, 1f);
        private readonly Texture2D oreTypeIcon;
        private readonly Texture2D poisonIcon;
        private GUIStyle heading;
        private int percent;
        private string progressLabel;
        private int targetCount;
        private readonly List<(string name, bool toxic, int count)> results = new();
        internal bool HasResults => results.Count > 0;

        internal OreScanHUD(Texture2D oreTypeIcon, Texture2D poisonIcon)
        {
            this.oreTypeIcon = oreTypeIcon;
            this.poisonIcon = poisonIcon;
        }

        internal void Begin()
        {
            percent = -1;
            results.Clear();
        }

        internal void Complete(string ore, bool poisonous)
        {
            for (int i = 0; i < results.Count; i++)
            {
                var result = results[i];
                if (result.name != ore || result.toxic != poisonous) continue;
                results[i] = (ore, poisonous, result.count + 1);
                return;
            }
            results.Add((ore, poisonous, 1));
        }

        internal void DrawProgress(float progress, int count, bool enhanced)
        {
            int nextPercent = Mathf.Clamp(Mathf.FloorToInt(progress * 100f), 0, 100);
            if (nextPercent != percent || targetCount != count)
            {
                percent = nextPercent;
                targetCount = count;
                progressLabel = count > 1 ? $"ANALYZING ×{count}... {percent}%" : $"ANALYZING... {percent}%";
            }
            Color accent = enhanced ? Blue : Green;
            Rect box = DrawPanel(39f, accent);
            DrawHeading(new Rect(box.x + 12f, box.y + 4f, box.width - 24f, 24f), progressLabel, accent);
            DrawRect(new Rect(box.x + 12f, box.y + 31f, (box.width - 24f) * Mathf.Clamp01(progress), 2f), accent);
        }

        internal void DrawResult()
        {
            if (results.Count == 1 && results[0].count == 1)
            {
                DrawHovered(results[0].name, results[0].toxic);
                return;
            }
            Rect box = DrawPanel(10f + results.Count * 24f, Blue);
            float y = box.y + 5f;
            foreach (var (name, toxic, count) in results)
            {
                DrawResultLine(box.x + 12f, y, $"{count}× {name.ToUpperInvariant()}", OreColor(name), oreTypeIcon);
                DrawResultLine(box.x + 126f, y, toxic ? "TOXIC" : "NEUTRAL",
                    toxic ? Green : Color.white, toxic ? poisonIcon : null);
                y += 24f;
            }
        }

        private static Color OreColor(string name) => name switch
        {
            "Emerald" => new Color(0.20f, 0.91f, 0.42f),
            "Ruby" => new Color(1f, 0.29f, 0.35f),
            _ => Color.white
        };

        internal void DrawHovered(string name, bool showPoison)
        {
            Rect box = DrawPanel(54f, Green);
            DrawResultLine(box.x + 12f, box.y + 5f, showPoison ? "TOXIC" : "NEUTRAL",
                showPoison ? Green : Color.white, showPoison ? poisonIcon : null);
            DrawResultLine(box.x + 12f, box.y + 27f, name.ToUpperInvariant(), OreColor(name), oreTypeIcon);
        }

        private void DrawResultLine(float x, float y, string label, Color color, Texture2D icon)
        {
            float width = heading.CalcSize(new GUIContent(label)).x;
            DrawHeading(new Rect(x, y, width, 22f), label, color);
            DrawIcon(new Rect(x + width + 4f, y + 3f, 16f, 16f), icon, color);
        }

        private void DrawHeading(Rect rect, string label, Color color)
        {
            heading.normal.textColor = color;
            GUI.Label(rect, label, heading);
        }

        private Rect DrawPanel(float height, Color accent)
        {
            if (heading == null)
            {
                heading = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            }
            const float width = 218f;
            var box = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f + 32f, width, height);
            DrawRect(box, Panel);
            DrawRect(new Rect(box.x, box.y, 2f, height), accent);
            return box;
        }

        private static void DrawRect(Rect rect, Color color) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);

        private static void DrawIcon(Rect rect, Texture2D icon, Color color)
        {
            if (icon != null) GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true, 0f, color, 0f, 0f);
        }
    }
}
