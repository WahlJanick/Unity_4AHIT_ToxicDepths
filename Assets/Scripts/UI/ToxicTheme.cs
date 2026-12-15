using SlimUI.ModernMenu;
using UnityEngine;
using UnityEngine.UIElements;

namespace ToxicDepths.UI
{
    internal static class ToxicTheme
    {
        private static ThemedUIData menu;
        private static StyleSheet stylesheet;
        private static ThemedUIData Menu => menu != null ? menu :
            (menu = Resources.Load<ThemedUIData>("Interface/MainMenuTheme"));

        internal static Color Accent => Menu != null ? Menu.currentColor : new Color(0.10f, 0.79f, 0.02f);
        internal static Color Text => Menu != null ? (Color)Menu.textColor : Color.white;
        internal static readonly Color Surface = new Color(0.055f, 0.085f, 0.066f);

        internal static void Apply(VisualElement root)
        {
            if (stylesheet == null) stylesheet = Resources.Load<StyleSheet>("Interface/ToxicTheme");
            if (stylesheet != null) root.styleSheets.Add(stylesheet);
            root.style.color = Text;
        }

        internal static void Outline(VisualElement element, float alpha = 1f)
        {
            Color accent = Accent;
            accent.a = alpha;
            element.style.borderTopColor = accent;
            element.style.borderBottomColor = accent;
            element.style.borderLeftColor = accent;
            element.style.borderRightColor = accent;
        }

        internal static void StyleButton(Button button)
        {
            button.AddToClassList("toxic-button");
            Outline(button, 0.58f);
        }
    }
}
