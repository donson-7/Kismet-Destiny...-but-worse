using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles weapon recoil spring recovery and procedural/clip audio feedback.
/// </summary>
[DefaultExecutionOrder(120)]
[DisallowMultipleComponent]
public class WeaponFeedbackController : MonoBehaviour
{
    [SerializeField] private PlayerGunSelector GunSelector;
    [SerializeField] private Health PlayerHealth;
    [SerializeField] private Transform GunParent;
    [SerializeField, Min(1f)] private float RecoilRecoverySpeed = 12f;
    [SerializeField, Min(0f)] private float MaxPitchKick = 12f;
    [SerializeField, Range(0f, 1f)] private float AudioVolume = 0.45f;

    private AudioSource audioSource;
    private GunScriptableObject subscribedGun;
    private bool wasReloading;
    private Vector3 baseLocalPos;
    private bool hasBasePos;
    private float pitchKick;
    private float yawKick;
    private float zKickback;

    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();

    private void Awake()
    {
        if (GunSelector == null) TryGetComponent(out GunSelector);
        if (PlayerHealth == null) TryGetComponent(out PlayerHealth);
        audioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (GunParent == null && GunSelector != null) GunParent = GunSelector.GunParentTransform;
        if (GunParent != null) { baseLocalPos = GunParent.localPosition; hasBasePos = true; }
    }

    private void OnEnable() { if (PlayerHealth != null) PlayerHealth.OnDamaged += HandlePlayerDamaged; }

    private void OnDisable()
    {
        UnsubscribeGun();
        if (PlayerHealth != null) PlayerHealth.OnDamaged -= HandlePlayerDamaged;
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in clipCache.Values) if (clip != null) Destroy(clip);
        clipCache.Clear();
    }

    private void Update()
    {
        GunScriptableObject active = GunSelector != null ? GunSelector.ActiveGun : null;
        if (active == subscribedGun) return;
        UnsubscribeGun();
        subscribedGun = active;
        wasReloading = false;
        if (subscribedGun != null)
        {
            subscribedGun.OnFired += HandleFired;
            subscribedGun.OnDryFire += HandleDryFire;
            subscribedGun.OnReloadStateChanged += HandleReload;
            subscribedGun.OnTargetHit += HandleHit;
        }
    }

    private void LateUpdate()
    {
        if (GunParent == null) return;
        if (!hasBasePos) { baseLocalPos = GunParent.localPosition; hasBasePos = true; }

        float t = Time.deltaTime * RecoilRecoverySpeed;
        pitchKick = Mathf.Lerp(pitchKick, 0f, t);
        yawKick = Mathf.Lerp(yawKick, 0f, t);
        zKickback = Mathf.Lerp(zKickback, 0f, t);

        GunParent.localRotation *= Quaternion.Euler(-pitchKick, yawKick, 0f);
        GunParent.localPosition = baseLocalPos + new Vector3(0f, 0f, -zKickback);
    }

    private void UnsubscribeGun()
    {
        if (subscribedGun == null) return;
        subscribedGun.OnFired -= HandleFired;
        subscribedGun.OnDryFire -= HandleDryFire;
        subscribedGun.OnReloadStateChanged -= HandleReload;
        subscribedGun.OnTargetHit -= HandleHit;
        subscribedGun = null;
    }

    private void HandleFired()
    {
        float kick = subscribedGun.ShootConfig != null ? subscribedGun.ShootConfig.RecoilKick : 1.5f;
        pitchKick = Mathf.Min(MaxPitchKick, pitchKick + kick * 1.4f);
        yawKick += Random.Range(-kick * 0.35f, kick * 0.35f);
        zKickback = Mathf.Min(0.22f, zKickback + kick * 0.025f);

        AudioClip custom = subscribedGun.ShootConfig != null ? subscribedGun.ShootConfig.FireClip : null;
        Play(custom ?? GetFireClip(subscribedGun.Type), 1f, Random.Range(0.95f, 1.05f));
    }

    private void HandleDryFire() =>
        Play(subscribedGun.ShootConfig?.EmptyClip ?? GetClip("Empty", 0.06f, 920f, 45f, 0.25f), 0.7f, 1f);

    private void HandleReload(bool reloading, float _)
    {
        if (reloading && !wasReloading)
            Play(subscribedGun.ShootConfig?.ReloadClip ?? GetClip("Reload", 0.14f, 620f, 22f, 0.35f), 0.75f, 1f);
        wasReloading = reloading;
    }

    private void HandleHit(RaycastHit _, float __) => Play(GetClip("Hit", 0.05f, 1350f, 55f, 0.15f), 0.55f, 1.05f);
    private void HandlePlayerDamaged(float _, Vector3 __, Vector3 ___) => Play(GetClip("Hurt", 0.18f, 110f, 14f, 0.6f), 0.85f, 1f);

    private void Play(AudioClip clip, float scale, float pitch)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip, AudioVolume * scale);
    }

    private AudioClip GetFireClip(GunType type) => type switch
    {
        GunType.Shotgun => GetClip("Shotgun", 0.24f, 95f, 11f, 0.72f),
        GunType.Sniper => GetClip("Sniper", 0.30f, 260f, 9f, 0.72f),
        GunType.Rifle => GetClip("Rifle", 0.11f, 185f, 24f, 0.72f),
        _ => GetClip("HandCannon", 0.18f, 150f, 15f, 0.72f)
    };

    private AudioClip GetClip(string key, float duration, float startFreq, float decay, float noiseMix)
    {
        if (clipCache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

        const int rate = 22050;
        int count = Mathf.Max(64, Mathf.RoundToInt(rate * duration));
        float[] samples = new float[count];
        uint seed = 0x1234567u;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * decay);
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(startFreq, startFreq * 0.35f, t / duration) * t);
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed & 0xFFFF) / 32768f) - 1f;
            samples[i] = Mathf.Clamp((tone * (1f - noiseMix) + noise * noiseMix) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(key, count, 1, rate, false);
        clip.SetData(samples, 0);
        clipCache[key] = clip;
        return clip;
    }
}
