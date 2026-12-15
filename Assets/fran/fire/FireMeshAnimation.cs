
using UnityEngine;

[RequireComponent(typeof(SkinnedMeshRenderer))]
public class FireSkinnedAnimation : MonoBehaviour
{
    public float speed = 3f;
    public float intensity = 0.15f;
    public float verticalMovement = 0.08f;

    private SkinnedMeshRenderer skinnedRenderer;
    private Mesh animatedMesh;
    private Vector3[] originalVertices;

    private float minY;
    private float maxY;

    void Start()
    {
        skinnedRenderer = GetComponent<SkinnedMeshRenderer>();

        // Copiamos el mesh original
        animatedMesh = Instantiate(skinnedRenderer.sharedMesh);
        skinnedRenderer.sharedMesh = animatedMesh;

        originalVertices = animatedMesh.vertices;

        minY = float.MaxValue;
        maxY = float.MinValue;

        foreach (Vector3 vertex in originalVertices)
        {
            minY = Mathf.Min(minY, vertex.y);
            maxY = Mathf.Max(maxY, vertex.y);
        }
    }

    void Update()
    {
        Vector3[] vertices = new Vector3[originalVertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 vertex = originalVertices[i];

            float height = Mathf.InverseLerp(
                minY, maxY, vertex.y
            );

            float noise = Mathf.PerlinNoise(
                vertex.x * 4f + vertex.y,
                Time.time * speed
            );

            vertex.x += (noise - 0.5f)
                        * intensity * height;

            vertex.y += Mathf.Sin(
                Time.time * speed + vertex.x * 5f
            ) * verticalMovement * height;

            vertices[i] = vertex;
        }

        animatedMesh.vertices = vertices;
        animatedMesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if (animatedMesh != null)
            Destroy(animatedMesh);
    }
}
