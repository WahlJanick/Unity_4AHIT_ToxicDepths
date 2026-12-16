using UnityEngine;
using UnityEngine.UI;

namespace ToxicDepths.UI
{
    [AddComponentMenu("Toxic Depths/UI/Vital Bar Scale")]
    public sealed class VitalBarScale : MaskableGraphic
    {
        private const int Divisions = 10;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            float pitch = rect.height / Divisions;
            float gap = Mathf.Min(2f, pitch * 0.2f);
            for (int i = 0; i < Divisions; i++)
            {
                float bottom = rect.yMin + i * pitch;
                float top = bottom + pitch;
                // Shade each cell independently so partial fills remain readable.
                AddStrip(mesh, rect, bottom, top, new Color(0f, 0f, 0f, 0.19f), Color.clear);
                if (i > 0)
                    AddStrip(mesh, rect, bottom - gap / 2f, bottom + gap / 2f, color, color);
            }
        }

        private static void AddStrip(VertexHelper mesh, Rect rect, float bottom, float top,
            Color lower, Color upper)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(rect.xMin, bottom), lower, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin, top), upper, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, top), upper, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMax, bottom), lower, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
