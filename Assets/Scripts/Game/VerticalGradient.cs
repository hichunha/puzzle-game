using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>Colours an Image from Top to Bottom (keeps the sprite's rounded 9-slice shape).</summary>
    public class VerticalGradient : BaseMeshEffect
    {
        public Color Top = Color.white;
        public Color Bottom = Color.white;

        public void Set(Color top, Color bottom)
        {
            Top = top;
            Bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Rect r = graphic.rectTransform.rect;
            UIVertex v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = Mathf.InverseLerp(r.yMin, r.yMax, v.position.y);
                Color baseColor = v.color;
                v.color = Color.Lerp(Bottom, Top, t) * baseColor;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
