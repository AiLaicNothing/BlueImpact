using UnityEngine;

[System.Serializable]
public class AttackStep
{
    [Header("VFX")]
    public GameObject attackVfx;
    [Tooltip("Delay AFTER hitTime before the VFX spawns.")]
    public float vfxSpawnTime;
    public float vfxDuration;
    public Vector3 vfxOffset = Vector3.zero;
    public Vector3 vfxScale = Vector3.one;
    public Vector3 vfxRotOffset = Vector3.zero;

    [Header("Animation")]
    [Tooltip("Animator state name of this step.")]
    public string name;
    [Tooltip("Minimum length of the step. The step ends at max(duration, comboWindowEnd).")]
    public float duration;

    [Header("Combo")]
    [Tooltip("From this time (since the step started) a queued input continues the combo.")]
    public float comboWindowStart;
    [Tooltip("After this time the combo can't continue. Inputs pressed earlier in the step are queued.")]
    public float comboWindowEnd;

    [Header("HitBox")]
    [Tooltip("Time since the step started when the hitbox is checked.")]
    public float hitTime;
    public Vector3 hitBoxSize = new Vector3(1, 1, 2);
    public Vector3 hitBoxOffSet = new Vector3(0, 0, 1);

    [Header("Movement")]
    [Tooltip("Distance of the forward lunge. It follows the model's facing and stops at walls/enemies.")]
    public float moveDis = 0f;
    [Tooltip("Time since the step started when the lunge begins. Should be before hitTime.")]
    public float moveStartTime = 0f;
    public float moveDuration = 0.12f;
    public AnimationCurve moveCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Tooltip("How fast the model turns toward the input before hitTime (Slerp speed, ~20+ is almost instant).")]
    public float turnSpeed = 80f;

    [Header("Movement Lock-On")]
    [Tooltip("With lock-on, the gap kept between the player and the enemy's SURFACE (any enemy size). ~0.3-0.5 keeps the hitbox in range.")]
    public float lockOnStopDistance = 0.4f;

    public HitData hitData;
}

