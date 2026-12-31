using UnityEngine;
using UnityEngine.UI;

namespace Framework.Abilities.UI
{
    /// <summary>UI画像の頂点色を左右の色で補間する。追加画像やマテリアルは不要。</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class CutinHorizontalGradient : BaseMeshEffect
    {
        private bool useGradient;
        private Color leftColor;
        private Color rightColor;

        /// <summary>グラデーションの有効状態と左右の色を更新する。</summary>
        public void Apply(bool active, Color left, Color right)
        {
            useGradient = active;
            leftColor = left;
            rightColor = right;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>画像の横方向に頂点色を補間する。</summary>
        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || !useGradient || vertices.currentVertCount == 0) return;
            UIVertex vertex = default;
            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                min = Mathf.Min(min, vertex.position.x);
                max = Mathf.Max(max, vertex.position.x);
            }
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.color = Color.Lerp(leftColor, rightColor, Mathf.InverseLerp(min, max, vertex.position.x));
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
