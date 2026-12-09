using System.Collections;
using UnityEngine;

/// <summary>
/// Avisos en el suelo para ataques de enemigos (círculos y rectángulos con LineRenderer).
/// Se crean, parpadean más rápido a medida que se acerca el golpe y se destruyen solos.
///
///   GroundTelegraph.Circle(centro, radio, duración, color);
///   GroundTelegraph.Rect(origen, dirección, largo, ancho, duración, color);
/// </summary>
public static class GroundTelegraph
{
    private static Material material;

    public static void Circle(Vector3 center, float radius, float duration, Color color, int segments = 40)
    {
        var points = new Vector3[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            points[i] = center + new Vector3(Mathf.Cos(a) * radius, 0.06f, Mathf.Sin(a) * radius);
        }
        Create(points, true, duration, color, Mathf.Clamp(radius * 0.04f, 0.06f, 0.2f));
    }

    /// <summary>Círculo que sigue a un objetivo (para "marcar" al jugador).</summary>
    public static void FollowCircle(Transform target, float radius, float duration, Color color, int segments = 32)
    {
        if (target == null) return;

        var points = new Vector3[segments];
        Create(points, true, duration, color, Mathf.Clamp(radius * 0.06f, 0.06f, 0.2f), out GameObject go);
        if (go == null) return;
        go.AddComponent<FollowTarget>().Init(go.GetComponent<LineRenderer>(), target, radius, segments);
    }

    public static void Rect(Vector3 origin, Vector3 direction, float length, float width, float duration, Color color)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
        direction.Normalize();

        Vector3 side = Vector3.Cross(Vector3.up, direction) * (width * 0.5f);
        Vector3 up = Vector3.up * 0.06f;
        Vector3 end = origin + direction * length;

        var points = new[]
        {
            origin - side + up, end - side + up, end + side + up, origin + side + up
        };
        Create(points, true, duration, color, 0.1f);
    }

    private static void Create(Vector3[] points, bool loop, float duration, Color color, float width)
    {
        Create(points, loop, duration, color, width, out _);
    }

    private static void Create(Vector3[] points, bool loop, float duration, Color color, float width, out GameObject go)
    {
        go = null;
        if (duration <= 0f) return;

        go = new GameObject("GroundTelegraph");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.positionCount = points.Length;
        lr.SetPositions(points);
        lr.widthMultiplier = width;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.material = GetMaterial();
        lr.startColor = lr.endColor = color;

        go.AddComponent<TelegraphBlink>().Init(lr, color, duration);
        Object.Destroy(go, duration + 0.05f);
    }

    private static Material GetMaterial()
    {
        if (material == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
            material = new Material(s) { name = "GroundTelegraph (runtime)" };
        }
        return material;
    }

    private class FollowTarget : MonoBehaviour
    {
        private LineRenderer lr;
        private Transform target;
        private float radius;
        private int segments;

        public void Init(LineRenderer line, Transform t, float r, int s)
        {
            lr = line; target = t; radius = r; segments = s;
            Update();
        }

        private void Update()
        {
            if (lr == null || target == null) return;

            Vector3 c = target.position;
            // Gira lento para que se note que está "apuntando"
            float spin = Time.time * 90f * Mathf.Deg2Rad;
            for (int i = 0; i < segments; i++)
            {
                float a = spin + i / (float)segments * Mathf.PI * 2f;
                lr.SetPosition(i, c + new Vector3(Mathf.Cos(a) * radius, 0.06f, Mathf.Sin(a) * radius));
            }
        }
    }

    private class TelegraphBlink : MonoBehaviour
    {
        private LineRenderer lr;
        private Color color;
        private float duration;
        private float start;

        public void Init(LineRenderer line, Color c, float d)
        {
            lr = line; color = c; duration = d; start = Time.time;
        }

        private void Update()
        {
            if (lr == null) return;

            float k = Mathf.Clamp01((Time.time - start) / duration);
            // Parpadea cada vez más rápido y termina sólido justo antes del golpe.
            float speed = Mathf.Lerp(6f, 28f, k);
            float a = k > 0.85f ? 1f : Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.time * speed) + 1f) * 0.5f);

            Color c = color;
            c.a *= a;
            lr.startColor = lr.endColor = c;
        }
    }
}
