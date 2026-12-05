using UnityEngine;
using System;
using System.Collections;
public class DestructibleObjects : MonoBehaviour, IDamageable
{
    private Rigidbody rb;
    AudioSource audioSource;
    Material thisMaterial;
    private Collider col;
    private Renderer[] rends;
    [SerializeField] GameObject brokenPrefab;
    [SerializeField] AudioClip destructionClip;
    [Header("Explosion Settings")]
    [SerializeField] float explosiveForce = 250;
    [SerializeField] float explosiveRadius = 2f;
    [SerializeField] float pieceFadeSpeed = 0.25f;
    [SerializeField] float pieceDestroyDelay = 2f;
    [SerializeField] float pieceSleepCheckDelay = 0.1f;

    [Header("Options")]
    [SerializeField] bool thisMaterialIsToon;
    [SerializeField] bool forPuzzles;
    [SerializeField] bool autoAlignCenters = true;
    [SerializeField] Vector3 spawnOffset = Vector3.zero;

    private Vector3 startPos;
    private Quaternion startRot;
    private bool wasKinematic;
    private float life = 1f;
    private bool isBroken = false;
    private void Awake()
    {
        startPos = transform.position;
        startRot = transform.rotation;
        rb = GetComponent<Rigidbody>(); 
        col = GetComponent<Collider>(); 
        rends = GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            thisMaterial = rends[0].sharedMaterial;
        }
        thisMaterial = GetComponent<Renderer>().sharedMaterial;
        //audioSource = GetComponent<AudioSource>();
    }
    public void TakeDamage(in DamageInfo info)
    {
        if (forPuzzles || isBroken) return;

        life -= info.damage;
        if(life <= 0)
        {
            Explode();
        }
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (!forPuzzles || isBroken) return;

        if (collision.gameObject.CompareTag("DestroyBox"))
        {
            Explode();
        }

    }
    public void Explode()
    {
        isBroken = true;
        //Vector3 currentAngularVel = rb != null ? rb.angularVelocity : Vector3.zero;
        if (rb != null)
        {
            wasKinematic = rb.isKinematic;
            if (forPuzzles)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            else
            {
                Destroy(rb);
            }
        }
        Bounds originalBounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;

        if (rends != null && rends.Length > 0)
        {
            originalBounds = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                originalBounds.Encapsulate(rends[i].bounds);
            }
            hasBounds = true;
        }
        Vector3 spawnPoition = transform.position;
        Vector3 explosionCenter = hasBounds ? originalBounds.center : transform.position;
        if (col != null) col.enabled = false;
        SetRenderersEnabled(false);

        if (destructionClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(destructionClip);
        }

        GameObject brokenInstance = Instantiate(brokenPrefab, transform.position, transform.rotation);
        brokenInstance.transform.localScale = gameObject.transform.localScale;

        Renderer[] brokenRenderers = brokenInstance.GetComponentsInChildren<Renderer>();

        if (autoAlignCenters && hasBounds && brokenRenderers.Length > 0)
        {
            Bounds brokenBounds = brokenRenderers[0].bounds;
            for (int i = 1; i < brokenRenderers.Length; i++)
            {
                brokenBounds.Encapsulate(brokenRenderers[i].bounds);
            }

            Vector3 centerDifference = originalBounds.center - brokenBounds.center;
            brokenInstance.transform.position += centerDifference;
        }

        if (spawnOffset != Vector3.zero)
        {
            brokenInstance.transform.position += transform.TransformDirection(spawnOffset);
        }

        if (!thisMaterialIsToon && thisMaterial != null)
        {
            foreach (Renderer r in brokenRenderers)
            {
                r.sharedMaterial = thisMaterial;
            }
        }

        Rigidbody[] rbs = brokenInstance.GetComponentsInChildren<Rigidbody>();
        foreach(Rigidbody body in rbs)
        {
            
           // body.angularVelocity = currentAngularVel;            
            body.AddExplosionForce(explosiveForce, explosionCenter, explosiveRadius);
        }

        StartCoroutine(FadeOutRigidbodies(rbs, brokenInstance));
    }
    IEnumerator FadeOutRigidbodies(Rigidbody[] rbs, GameObject brokenInstance)
    {
        WaitForSeconds wait = new WaitForSeconds(pieceSleepCheckDelay);
        int activeRbs = rbs.Length;

        while(activeRbs > 0)
        {
            yield return wait;
            //activeRbs = rbs.Length;
            foreach (Rigidbody rb in rbs)
            {
                if (rb.IsSleeping())
                {
                    activeRbs--;
                }
            }
        }
        yield return new WaitForSeconds(pieceDestroyDelay);

        float time = 0;
        Renderer[] renderers = Array.ConvertAll(rbs, GetRendererFromRigidbody);
        foreach(Rigidbody body in rbs)
        {
            Destroy(body.GetComponent<Collider>());
            Destroy(body);
        }
        while (time < 1)
        {
            float step = Time.deltaTime * pieceFadeSpeed;
            foreach (Renderer r in renderers)
            {
                r.transform.Translate(Vector3.down * (step / r.bounds.size.y), Space.World);
            }
            time += step;
            yield return null;
        }
        foreach(Renderer r in renderers)
        {
            Destroy(r.gameObject);
        }
        Destroy(brokenInstance);

        if (forPuzzles)
        {
            ResetPuzzle();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    void ResetPuzzle()
    {
        transform.position = startPos;
        transform.rotation = startRot;

        if (rb != null)
        {
            rb.isKinematic = wasKinematic;
            if (!wasKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }


        if (col != null) col.enabled = true;
        SetRenderersEnabled(true);

        isBroken = false;
    }
    Renderer GetRendererFromRigidbody(Rigidbody rb)
    {
        return rb.GetComponent<Renderer>();
    }

    void SetRenderersEnabled(bool state)
    {
        if (rends == null) return;
        foreach (Renderer r in rends)
        {
            if (r != null) r.enabled = state;
        }
    }

}
