using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ToxicDepths.UI
{
    // One UI Toolkit panel per menu. The market keeps its own panel and style sheet.
    internal sealed class MenuView : IDisposable
    {
        private readonly GameObject host;
        private readonly PanelSettings panel;
        internal readonly VisualElement Content;
        internal readonly VisualElement Root;

        internal MenuView(Scene scene, bool paused)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Sepp/MarketTheme");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1152, 720);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.sortingOrder = 300;

            host = new GameObject(paused ? "Pause Menu" : "Main Menu");
            SceneManager.MoveGameObjectToScene(host, scene);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(Resources.Load<StyleSheet>("Interface/Menu"));
            Root = Element(root, "menu");
            Root.EnableInClassList("paused", paused);
            var shade = Element(Root, "shade");
            shade.pickingMode = PickingMode.Ignore;
            shade.generateVisualContent += DrawShade;
            Content = Element(Root, "content");
        }

        // Fade behind the text, leaving the lantern and the shop unobscured.
        private static void DrawShade(MeshGenerationContext context)
        {
            var bounds = context.visualElement.contentRect;
            var mesh = context.Allocate(6, 12);
            void Edge(float x, byte opacity)
            {
                var vertex = new Vertex { tint = new Color32(5, 15, 20, opacity) };
                vertex.position = new Vector3(x, 0, Vertex.nearZ);
                mesh.SetNextVertex(vertex);
                vertex.position.y = bounds.height;
                mesh.SetNextVertex(vertex);
            }
            Edge(0, 248);
            Edge(bounds.width * 0.30f, 213);
            Edge(bounds.width, 0);
            mesh.SetAllIndices(new ushort[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 });
        }

        internal static VisualElement Element(VisualElement parent, string style)
        {
            var element = new VisualElement();
            element.AddToClassList(style);
            parent.Add(element);
            return element;
        }

        internal static Label Label(VisualElement parent, string text, string style)
        {
            var label = new Label(text);
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        internal static Button Button(VisualElement parent, string text, string style, Action action)
        {
            var button = new Button { text = text };
            if (action != null) button.clicked += action;
            button.AddToClassList(style);
            parent.Add(button);
            return button;
        }

        internal Button ActionButton(string caption, Action clicked, bool primary = false)
        {
            var button = Button(Content, caption, "action", clicked);
            button.EnableInClassList("primary", primary);
            var arrow = Element(button, "arrow");
            arrow.pickingMode = PickingMode.Ignore;
            return button;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(host);
            UnityEngine.Object.Destroy(panel);
        }
    }
}
