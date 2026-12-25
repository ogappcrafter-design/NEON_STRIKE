#if UNITY_EDITOR
// Assets/NeonStrike/Scripts/Editor/ModelMeasure.cs
// We Who Remain — how big is this model, really?
//
// A skinned model's Renderer.bounds is empty or wrong until it has been drawn, and the cloud build never
// draws anything (batch mode). Guessing from the mesh's raw size got the Architecture knight minion
// measured as ~172 m tall, so it was shrunk to about 1 cm and was invisible in game (only its health
// bar showed). This poses every skinned vertex with its bones, the same maths the GPU uses, so the
// measured size is what the player sees.

using UnityEngine;

public static class ModelMeasure
{
    /// <summary>World-space bounds of everything visible under <paramref name="go"/>.</summary>
    public static bool WorldBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (r is SkinnedMeshRenderer smr) { Skinned(smr, ref b, ref any); continue; }
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var m = r.transform.localToWorldMatrix;
                var mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center, e = mb.extents;
                for (int i = 0; i < 8; i++)
                    Add(m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)), ref b, ref any);
            }
            else if (r.bounds.size.sqrMagnitude > 1e-8f) { Add(r.bounds.min, ref b, ref any); Add(r.bounds.max, ref b, ref any); }
        }
        return any;
    }

    static void Skinned(SkinnedMeshRenderer smr, ref Bounds b, ref bool any)
    {
        var mesh = smr.sharedMesh;
        if (mesh == null) return;
        Vector3[] verts;
        try { verts = mesh.vertices; } catch { verts = null; }
        if (verts == null || verts.Length == 0)
        {
            // Unreadable mesh: fall back to its own box at the renderer (rough, but never 0)
            var m0 = smr.transform.localToWorldMatrix;
            Add(m0.MultiplyPoint3x4(mesh.bounds.min), ref b, ref any); Add(m0.MultiplyPoint3x4(mesh.bounds.max), ref b, ref any);
            return;
        }
        var bones = smr.bones;
        var weights = mesh.boneWeights;
        var bind = mesh.bindposes;
        if (bones == null || bones.Length == 0 || weights == null || weights.Length != verts.Length || bind == null || bind.Length == 0)
        {
            var m = smr.transform.localToWorldMatrix;
            foreach (var v in verts) Add(m.MultiplyPoint3x4(v), ref b, ref any);
            return;
        }
        var skin = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            skin[i] = bones[i] != null && i < bind.Length ? bones[i].localToWorldMatrix * bind[i] : smr.transform.localToWorldMatrix;
        int step = Mathf.Max(1, verts.Length / 30000);
        for (int i = 0; i < verts.Length; i += step)
        {
            var w = weights[i];
            Vector3 v = verts[i];
            Vector3 p = Mat(skin, w.boneIndex0).MultiplyPoint3x4(v) * w.weight0
                      + Mat(skin, w.boneIndex1).MultiplyPoint3x4(v) * w.weight1
                      + Mat(skin, w.boneIndex2).MultiplyPoint3x4(v) * w.weight2
                      + Mat(skin, w.boneIndex3).MultiplyPoint3x4(v) * w.weight3;
            float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            if (sum > 1e-4f && Mathf.Abs(sum - 1f) > 1e-3f) p /= sum;
            Add(p, ref b, ref any);
        }
    }

    static Matrix4x4 Mat(Matrix4x4[] m, int i) => m[Mathf.Clamp(i, 0, m.Length - 1)];

    static void Add(Vector3 p, ref Bounds b, ref bool any)
    {
        if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
        else b.Encapsulate(p);
    }
}
#endif
