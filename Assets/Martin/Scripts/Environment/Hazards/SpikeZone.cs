using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpikeZone : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField] private float timeBtwHit = 1f;
    [SerializeField] private float duration = 5f;
    [SerializeField] private float delayActivation = 0.5f;
    [SerializeField] Animator anim;
    [Header("Hitbox")]
    [SerializeField] private Vector3 offsetHitBox = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private Vector3 hitBoxSize = new Vector3(1f, 1f, 1f);
    [SerializeField] private LayerMask targetMask;
    [SerializeField] private float damage = 10f;
    [Tooltip("Tiempo mínimo entre dos daños al mismo objetivo, aunque tenga varios colliders.")]
    [SerializeField] private float targetCooldown = 1f;

    [Header("Audio")]
    [SerializeField] private AudioClip spikeOutSound;
    [SerializeField, Range(0f, 1f)] private float spikeOutVolume = 0.9f;
    [Tooltip("Opcional (3D, salida SFX). Con él se varía el tono cada vez.")]
    [SerializeField] private AudioSource audioSource;

    [Header("Debug")]
    [SerializeField] private bool debug;
    [SerializeField] private GameObject debugBox;

    private bool isActive;
    private bool hasStarted;
    private Coroutine spikeRoutine;
    private GameObject debugBoxInstance;
    private readonly Dictionary<IDamageable, float> lastHitTime = new();
    private readonly HashSet<IDamageable> hitThisTick = new();
    private bool spikesOut;
    private void Start()
    {
        anim.SetBool("Spike", false);
    }
    private void Update()
    {
        if (!isActive) return;

        if (debug && debugBoxInstance != null)
        {
            DebugHitBox();
        }
    }


    private IEnumerator SpikeRoutine()
    {
        yield return new WaitForSeconds(delayActivation);

        isActive = true;
        spikesOut = false;

        float timer = duration;
        float hitTimer = 0f;

        if (debug)
        {
            DebugHitBox();
        }

        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            hitTimer += Time.deltaTime;

            if (hitTimer >= timeBtwHit)
            {
                if (!spikesOut)
                {
                    spikesOut = true;
                    PlaySpikeSound();
                }

                anim.SetBool("Spike", true);
                DealDamage();
                hitTimer = 0f;
            }

            yield return null;
        }

        isActive = false;

        if (debugBoxInstance != null)
        {
            Destroy(debugBoxInstance);
            debugBoxInstance = null;
        }

        spikeRoutine = null;
        hasStarted = false;
    }

    private void DealDamage()
    {
        Vector3 center = transform.TransformPoint(offsetHitBox);
        Quaternion rotation = transform.rotation;

        Collider[] hits = Physics.OverlapBox(center, hitBoxSize * 0.5f, rotation, targetMask);
        hitThisTick.Clear();

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null) continue;

            // El jugador tiene varios colliders: un solo golpe por objetivo y con espera entre golpes.
            if (!hitThisTick.Add(damageable)) continue;
            if (lastHitTime.TryGetValue(damageable, out float last) && Time.time - last < targetCooldown) continue;
            lastHitTime[damageable] = Time.time;

            DamageInfo info = new DamageInfo
            {
                damage = damage,
   
            };

            damageable.TakeDamage(in info);
        }
    }

    private void DebugHitBox()
    {
        if (!debug || debugBox == null) return;

        Vector3 center = transform.TransformPoint(offsetHitBox);
        Quaternion rotation = transform.rotation;

        if (debugBoxInstance == null)
        {
            debugBoxInstance = Instantiate(debugBox);
        }

        debugBoxInstance.transform.SetPositionAndRotation(center, rotation);
        debugBoxInstance.transform.localScale = hitBoxSize;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasStarted) return;

        if (other.gameObject.CompareTag("Player"))
        {
            hasStarted = true;

            if (spikeRoutine != null)
            {
                StopCoroutine(spikeRoutine);
            }

            spikeRoutine = StartCoroutine(SpikeRoutine());
        }
    }

    public void DisableAnimator()
    {
        anim.SetBool("Spike", false);
        spikesOut = false;
    }

    private void PlaySpikeSound()
    {
        if (spikeOutSound == null) return;

        if (audioSource != null)
        {
            audioSource.pitch = Random.Range(0.93f, 1.07f);
            audioSource.PlayOneShot(spikeOutSound, spikeOutVolume);
        }
        else if (Audio_Manager.Instance != null)
            Audio_Manager.Instance.PlaySFX3D(spikeOutSound, transform.position, spikeOutVolume);
        else
            AudioSource.PlayClipAtPoint(spikeOutSound, transform.position, spikeOutVolume);
    }
}
