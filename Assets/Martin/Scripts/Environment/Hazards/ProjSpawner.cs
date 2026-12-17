using UnityEngine;

public class ProjSpawner : MonoBehaviour
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float damage;
    [SerializeField] private float timeBtwShoot = 2f;

    [Header("Audio")]
    [SerializeField] private AudioClip[] shootSounds;
    [SerializeField, Range(0f, 1f)] private float shootVolume = 0.8f;
    [Tooltip("Opcional (3D, salida SFX). Con él se varía el tono en cada disparo.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private Vector2 pitchRange = new(0.92f, 1.08f);
    private float timer;

    private bool playerIsClose;

    private void Update()
    {
        timer += Time.deltaTime;

        if (timer >= timeBtwShoot)
        {
            Shoot();
            timer = 0f;
        }
    }

    private void Shoot()
    {
        if (firePoint == null) return;
        if (bulletPrefab == null) return;

        GameObject proj = Instantiate(bulletPrefab, firePoint.position, firePoint.rotation);

        var Projectile = proj.GetComponent<E_Projectile>();

        Projectile.InitProj(damage, transform.forward);

        PlayShootSound();
    }

    private void PlayShootSound()
    {
        if (shootSounds == null || shootSounds.Length == 0) return;

        AudioClip clip = shootSounds[Random.Range(0, shootSounds.Length)];
        if (clip == null) return;

        if (audioSource != null)
        {
            audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
            audioSource.PlayOneShot(clip, shootVolume);
        }
        else if (Audio_Manager.Instance != null)
            Audio_Manager.Instance.PlaySFX3D(clip, firePoint.position, shootVolume);
        else
            AudioSource.PlayClipAtPoint(clip, firePoint.position, shootVolume);
    }
}
