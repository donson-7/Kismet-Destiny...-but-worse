using UnityEngine;

[CreateAssetMenu(fileName = "Shoot Config", menuName = "Guns/Shoot Config", order = 2)]
public class ShootConfig : ScriptableObject
{
    public LayerMask HitMask;
    public Vector3 Spread = new Vector3(0.1f, 0.1f, 0.1f);
    public float FireRate = 0.25f;
    [Min(1f)]
    public float BaseDamage = 25f;
    [Min(1)]
    public int MagazineSize = 12;
    [Min(0.1f)]
    public float ReloadDuration = 1.4f;
    [Min(1)]
    public int PelletsPerShot = 1;
    public float FalloffStartDistance = 15f;
    public float FalloffEndDistance = 35f;
    [Range(0.1f, 1f)] public float MinFalloffMultiplier = 0.35f;

    [Header("Audio (Optional)")]
    public AudioClip FireClip;
    public AudioClip ReloadClip;
    public AudioClip EmptyClip;

    public float GetDamageAtDistance(float dist) =>
        FalloffEndDistance <= FalloffStartDistance || dist <= FalloffStartDistance
            ? Mathf.Max(0f, BaseDamage)
            : Mathf.Max(0f, BaseDamage * Mathf.Lerp(1f, MinFalloffMultiplier, Mathf.Clamp01((dist - FalloffStartDistance) / (FalloffEndDistance - FalloffStartDistance))));
}
