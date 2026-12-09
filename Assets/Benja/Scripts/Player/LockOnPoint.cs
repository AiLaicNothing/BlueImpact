using UnityEngine;

/// <summary>
/// Marca el punto exacto al que apunta el lock-on en este enemigo (por ejemplo, el pecho de un boss alto).
/// Ponlo en un objeto vacío hijo del enemigo. Si el enemigo tiene varios modelos (fases),
/// puede haber uno en cada modelo: se usa el que esté activo.
/// Sin este componente, el lock-on apunta a la posición del enemigo + la altura configurada.
/// </summary>
public class LockOnPoint : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, 0.25f);
    }
}
