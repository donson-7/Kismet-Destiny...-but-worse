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
    [Min(0f)]
    public float RecoilKick = 1.5f;

    [Header("Audio (Optional)")]
    public AudioClip FireClip;
    public AudioClip ReloadClip;
    public AudioClip EmptyClip;
}
