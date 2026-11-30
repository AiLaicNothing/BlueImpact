using UnityEngine;

/// <summary>
/// Permite que un PuzzleReceiver encienda o apague una MovingPlatform.
/// Agrégalo junto a la plataforma (con "Start Moving On Awake" desactivado)
/// y arrástralo a la lista Targets del PuzzleReceiver.
/// </summary>
public class PuzzlePlatformTarget : PuzzleBase
{
    [SerializeField] private MovingPlatform platform;
    [Tooltip("Si el puzzle se desactiva (p. ej. sueltan la placa), la plataforma se detiene.")]
    [SerializeField] private bool stopOnDeactivate = true;

    private void Awake()
    {
        if (platform == null) platform = GetComponent<MovingPlatform>();
    }

    public override void Activate()
    {
        platform?.ResumePlatform();
    }

    public override void Deactivate()
    {
        if (stopOnDeactivate) platform?.StopPlatform();
    }
}
