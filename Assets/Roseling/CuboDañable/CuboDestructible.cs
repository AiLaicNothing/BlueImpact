using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Objeto que se rompe con una cantidad de golpes (no con vida).
/// Cada golpe cambia al siguiente modelo de la lista: intacto -> dañado -> muy dañado...
/// </summary>
public class CuboDestructible : MonoBehaviour, IDamageable
{
    [Header("Golpes")]
    [Tooltip("Golpes necesarios para romperlo.")]
    [Min(1)] public int golpesNecesarios = 3;
    [Tooltip("Tiempo mínimo entre golpes. Evita que un solo ataque cuente varias veces (varias hitbox en el mismo frame).")]
    [SerializeField] private float tiempoEntreGolpes = 0.15f;

    [Header("Modelos (en orden: intacto, dañado, ...)")]
    [Tooltip("Cada golpe activa el siguiente modelo. Si hay menos modelos que golpes, se queda en el último.")]
    public GameObject[] modelos;
    [Tooltip("Modelo opcional que aparece al romperse (escombros). Vacío = solo desaparece.")]
    public GameObject modeloRoto;
    [Tooltip("Segundos antes de destruir el objeto al romperse.")]
    [SerializeField] private float destruirDespuesDe = 1f;

    [Header("Feedback (opcional)")]
    [SerializeField] private AudioClip sonidoGolpe;
    [SerializeField] private AudioClip sonidoRotura;
    [SerializeField] private GameObject vfxGolpe;     // prefab
    [SerializeField] private GameObject vfxRotura;    // prefab
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float sacudidaGolpe = 0.1f;
    [SerializeField] private float sacudidaRotura = 0.35f;
    [Tooltip("Pequeño 'salto' de escala al recibir un golpe.")]
    [SerializeField] private float escalaGolpe = 1.08f;

    // Campos antiguos (vida): se pasan solos a 'modelos'
    [HideInInspector] public GameObject cuboDanio1;
    [HideInInspector] public GameObject cuboRestos;

    public int GolpesRecibidos { get; private set; }
    public bool EstaRoto { get; private set; }

    private float siguienteGolpe;
    private Vector3 escalaBase;
    private Coroutine punchRoutine;

    private void OnValidate()
    {
        // Migración desde la versión con vida
        if ((modelos == null || modelos.Length == 0) && cuboDanio1 != null)
        {
            modelos = cuboRestos != null ? new[] { cuboDanio1, cuboRestos } : new[] { cuboDanio1 };
        }
    }

    private void Start()
    {
        escalaBase = transform.localScale;
        MostrarModelo(0);
        if (modeloRoto != null) modeloRoto.SetActive(false);
    }

    public void TakeDamage(in DamageInfo info)
    {
        if (EstaRoto || Time.time < siguienteGolpe) return;
        siguienteGolpe = Time.time + tiempoEntreGolpes;

        GolpesRecibidos++;

        if (GolpesRecibidos >= golpesNecesarios)
        {
            Romper();
            return;
        }

        MostrarModelo(GolpesRecibidos);

        PuzzleFeedback.Play(sonidoGolpe, transform.position);
        PuzzleFeedback.Shake(impulseSource, sacudidaGolpe);
        Spawn(vfxGolpe);

        if (escalaGolpe > 1f)
        {
            if (punchRoutine != null) StopCoroutine(punchRoutine);
            punchRoutine = StartCoroutine(Punch());
        }
    }

    private void Romper()
    {
        EstaRoto = true;

        MostrarModelo(-1);                                  // oculta todos los modelos
        if (modeloRoto != null) modeloRoto.SetActive(true);

        // Que no siga bloqueando ni recibiendo golpes
        foreach (var col in GetComponentsInChildren<Collider>())
        {
            if (modeloRoto != null && col.transform.IsChildOf(modeloRoto.transform)) continue;
            col.enabled = false;
        }

        PuzzleFeedback.Play(sonidoRotura, transform.position);
        PuzzleFeedback.Shake(impulseSource, sacudidaRotura);
        Spawn(vfxRotura);

        Destroy(gameObject, destruirDespuesDe);
    }

    // Activa solo el modelo del índice (se queda en el último si hay menos modelos que golpes). -1 = ninguno.
    private void MostrarModelo(int indice)
    {
        if (modelos == null || modelos.Length == 0) return;

        int activo = indice < 0 ? -1 : Mathf.Min(indice, modelos.Length - 1);

        for (int i = 0; i < modelos.Length; i++)
        {
            if (modelos[i] != null) modelos[i].SetActive(i == activo);
        }
    }

    private void Spawn(GameObject prefab)
    {
        if (prefab == null) return;
        Destroy(Instantiate(prefab, transform.position, Quaternion.identity), 3f);
    }

    private IEnumerator Punch()
    {
        Vector3 grande = escalaBase * escalaGolpe;
        const float dur = 0.06f;

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(escalaBase, grande, t / dur);
            yield return null;
        }
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(grande, escalaBase, t / dur);
            yield return null;
        }

        transform.localScale = escalaBase;
        punchRoutine = null;
    }
}
