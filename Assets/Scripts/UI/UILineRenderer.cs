// Assets/Scripts/UI/UILineRenderer.cs
// Neon Strike — UI LINE RENDERER
// Minimal single-segment line for Canvas space (used for the champion-select
// Family Bond gold connector). Draws one quad between two anchored points.
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class UILineRenderer : Graphic
{
    public Vector2 pointA;
    public Vector2 pointB;
    public float thickness = 3f;

    public void SetEndpoints(Vector2 a, Vector2 b)
    {
        pointA = a; pointB = b;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 dir = (pointB - pointA).normalized;
        Vector2 normal = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);

        var v = UIVertex.simpleVert;
        v.color = color;

        v.position = pointA - normal; vh.AddVert(v);
        v.position = pointA + normal; vh.AddVert(v);
        v.position = pointB + normal; vh.AddVert(v);
        v.position = pointB - normal; vh.AddVert(v);

        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }
}
