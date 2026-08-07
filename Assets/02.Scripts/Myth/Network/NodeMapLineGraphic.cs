using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.Network
{
    public class NodeMapLineGraphic : Graphic
    {
        [SerializeField] private float thickness = 6f;

        private Vector2 startPoint;
        private Vector2 endPoint;

        public void SetLine(Vector2 start, Vector2 end, Color lineColor, float lineThickness)
        {
            startPoint = start;
            endPoint = end;
            color = lineColor;
            thickness = lineThickness;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Vector2 direction = endPoint - startPoint;
            if (direction.sqrMagnitude <= 0.01f)
            {
                return;
            }

            // UI Graphic 위에 두께가 있는 사각형 선분을 직접 그린다.
            Vector2 normal = new Vector2(-direction.y, direction.x).normalized * (thickness * 0.5f);
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;

            vertex.position = startPoint - normal;
            vh.AddVert(vertex);
            vertex.position = startPoint + normal;
            vh.AddVert(vertex);
            vertex.position = endPoint + normal;
            vh.AddVert(vertex);
            vertex.position = endPoint - normal;
            vh.AddVert(vertex);

            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
