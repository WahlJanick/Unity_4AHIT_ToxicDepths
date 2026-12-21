using UnityEngine;
using UnityEngine.UI;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Vital Bar Scale")]
    public sealed class VitalBarScale : MaskableGraphic
    {
        [SerializeField] private bool stamina;
        private float fraction = 1f;
        private float capacity = 1f;
        private bool exhausted;

        public void SetLevel(float value, float limit = 1f, bool recovering = false)
        {
            limit = Mathf.Clamp01(limit);
            value = Mathf.Clamp(value, 0f, limit);
            if (Mathf.Approximately(value, fraction) && Mathf.Approximately(capacity, limit)
                && exhausted == recovering) return;

            fraction = value;
            capacity = limit;
            exhausted = recovering;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width < 60 || r.height < 18) return;

            Color ink = new Color32(9, 20, 17, 246);
            Color tint = color;
            if (stamina && exhausted) tint = new Color32(255, 178, 80, 255);
            if (!stamina && fraction < 0.30f)
                tint = Color.Lerp(new Color32(255, 85, 58, 255), new Color32(255, 195, 72, 255), fraction / 0.30f);

            float left = r.xMin, y = r.center.y, right = r.xMax;
            float a = left + 41, b = right - 13;
            float end = Mathf.Lerp(a, b, fraction);
            float cap = Mathf.Lerp(a, b, capacity);

            // The broad left bevel houses the glyph. The thinner rail and fill share a slanted end.
            Plate(mesh, r, 0, ink);
            Plate(mesh, r, 1, Color.Lerp(new Color32(66, 83, 72, 255), tint, .18f));
            Plate(mesh, r, 2.5f, new Color32(17, 34, 28, 255));
            Rail(mesh, a - 2, b + 2, y, 10, ink, ink);
            Rail(mesh, a, b, y, 8, new Color32(28, 48, 44, 255), new Color32(39, 61, 54, 255));
            Rail(mesh, a, end, y, 8, Color.Lerp(tint, ink, .24f), Color.Lerp(tint, Color.white, .18f));
            Rail(mesh, Mathf.Max(a, end - 2), end, y, 8, tint, Color.Lerp(tint, Color.white, .78f));

            if (stamina)
            {
                // A dark striped tail is lost capacity. The plain track can still refill.
                Rail(mesh, cap, b, y, 8, ink, ink);
                Color stripe = new Color32(120, 115, 86, 175);
                for (float x = b - 2; x > cap; x -= 6)
                    Rail(mesh, x, x + 2, y, 8, stripe, stripe);
                if (b - cap > 1)
                    Rail(mesh, cap, cap + 1, y, 8, stripe, stripe);
                Chevron(mesh, left + 10, y, tint);
                Chevron(mesh, left + 19, y, tint);
            }
            else
            {
                for (int i = 1; i < 5; i++)
                {
                    float tick = Mathf.Lerp(a, b, i / 5f);
                    Rail(mesh, tick - 1, tick + 1, y, 8, ink, ink);
                }
                // Bolt with a continuous waist.
                Quad(mesh, new(left + 10, y - 1), new(left + 19, y + 11),
                    new(left + 26, y + 11), new(left + 19, y - 1), tint, tint);
                Quad(mesh, new(left + 14, y - 12), new(left + 19, y + 2),
                    new(left + 29, y + 2), new(left + 14, y - 12), tint, tint);
            }
        }

        private static void Plate(VertexHelper mesh, Rect r, float inset, Color tint)
        {
            float l = r.xMin + inset, b = r.yMin + inset, t = r.yMax - inset;
            float right = r.xMax - inset, cut = 7 - inset * .5f;
            Quad(mesh, new(l, b + cut), new(l, t - cut), new(l + cut, t), new(l + cut, b), tint, tint);
            Quad(mesh, new(l + cut, b), new(l + cut, t), new(right, t), new(right - 10, b), tint, tint);
        }

        private static void Chevron(VertexHelper mesh, float x, float y, Color tint)
        {
            Quad(mesh, new(x + 6, y), new(x, y + 9), new(x + 5, y + 9), new(x + 11, y), tint, tint);
            Quad(mesh, new(x, y - 9), new(x + 6, y), new(x + 11, y), new(x + 5, y - 9), tint, tint);
        }

        private static void Rail(VertexHelper mesh, float left, float right, float y, float half,
            Color bottom, Color top)
        {
            if (right <= left) return;
            float lean = half * .3f;
            Quad(mesh, new(left - lean, y - half), new(left + lean, y + half),
                new(right + lean, y + half), new(right - lean, y - half), bottom, top);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Color bottom, Color top)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(a, bottom, Vector2.zero);
            mesh.AddVert(b, top, Vector2.zero);
            mesh.AddVert(c, top, Vector2.zero);
            mesh.AddVert(d, bottom, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            if (a != d) mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
