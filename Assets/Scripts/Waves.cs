using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class SimpleWater : MonoBehaviour
{
    [Header("Waves")]
    public float waveHeight = 0.5f;
    public float waveLength = 2.5f;
    public float waveSpeed = 1.5f;

    [Header("Texture scroll (optional)")]
    public Vector2 scrollSpeed = new Vector2(0.03f, 0.02f);

    Mesh mesh;
    Vector3[] baseVerts, verts;
    Material mat;
    string texProp;

    void Start()
    {
        mesh = GetComponent<MeshFilter>().mesh;
        baseVerts = mesh.vertices;
        verts = new Vector3[baseVerts.Length];
        mat = GetComponent<Renderer>().material;
        texProp = mat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
    }

    void Update()
    {
        for (int i = 0; i < baseVerts.Length; i++)
        {
            Vector3 v = baseVerts[i];
            v.y = LocalWaveY(v.x, v.z);
            verts[i] = v;
        }
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mat.SetTextureOffset(texProp, scrollSpeed * Time.time);
    }

    // The one wave formula, shared by the mesh and by GetHeight so they always match
    float LocalWaveY(float x, float z)
    {
        float t = Time.time * waveSpeed;
        return Mathf.Sin(x / waveLength + t) * waveHeight
             + Mathf.Cos(z / waveLength + t * 0.8f) * waveHeight * 0.5f;
    }

    // World-space Y of the water surface at any world position
    public float GetHeight(Vector3 worldPos)
    {
        Vector3 local = transform.InverseTransformPoint(worldPos);
        local.y = LocalWaveY(local.x, local.z);
        return transform.TransformPoint(local).y;
    }

    // Which way the surface is facing (used to tilt the board)
    public Vector3 GetNormal(Vector3 worldPos, float step = 0.5f)
    {
        float hL = GetHeight(worldPos - Vector3.right * step);
        float hR = GetHeight(worldPos + Vector3.right * step);
        float hB = GetHeight(worldPos - Vector3.forward * step);
        float hF = GetHeight(worldPos + Vector3.forward * step);
        return new Vector3(hL - hR, 2f * step, hB - hF).normalized;
    }
}