using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles weapon/hit/damage audio feedback and visual weapon recoil with spring recovery.
/// </summary>
[DefaultExecutionOrder(120)]
[DisallowMultipleComponent]
public class WeaponFeedbackController : MonoBehaviour
{
    [SerializeField]
    private PlayerGunSelector GunSelector;
    [SerializeField]
    private Health PlayerHealth;
    [SerializeField]
    private Transform GunParent;
    [SerializeField, Min(1f)]
    private float RecoilRecoverySpeed = 12f;
    [SerializeField, Min(0f)]
    private float MaxPitchKick = 12f;
    [SerializeField, Range(0f, 1f)]
    private float AudioVolume = 0.45f;

    private AudioSource audioSource;
    private GunScriptableObject subscribedGun;
    private bool wasReloading;

    private Vector3 baseGunParentLocalPos;
    private bool hasBaseLocalPos;
    private float currentPitchKick;
    private float currentYawKick;
    private float currentZKickback;

    private readonly Dictionary<GunType, AudioClip> generatedFireClips = new Dictionary<GunType, AudioClip>();
    private AudioClip generatedReloadClip;
    private AudioClip generatedEmptyClip;
    private AudioClip generatedHitTickClip;
    private AudioClip generatedHurtClip;

    private void Awake()
    {
        if (GunSelector == null)
        {
            TryGetComponent(out GunSelector);
        }

        if (PlayerHealth == null)
        {
            TryGetComponent(out PlayerHealth);
        }

        if (!TryGetComponent(out audioSource))
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (GunParent == null && GunSelector != null)
        {
            GunParent = GunSelector.GunParentTransform;
        }

        if (GunParent != null)
        {
            baseGunParentLocalPos = GunParent.localPosition;
            hasBaseLocalPos = true;
        }
    }

    private void OnEnable()
    {
        if (PlayerHealth != null)
        {
            PlayerHealth.OnDamaged += HandlePlayerDamaged;
        }
    }

    private void OnDisable()
    {
        UnsubscribeGun();
        if (PlayerHealth != null)
        {
            PlayerHealth.OnDamaged -= HandlePlayerDamaged;
        }
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in generatedFireClips.Values)
        {
            if (clip != null) Destroy(clip);
        }

        generatedFireClips.Clear();
        if (generatedReloadClip != null) Destroy(generatedReloadClip);
        if (generatedEmptyClip != null) Destroy(generatedEmptyClip);
        if (generatedHitTickClip != null) Destroy(generatedHitTickClip);
        if (generatedHurtClip != null) Destroy(generatedHurtClip);
    }

    private void Update()
    {
        SyncGunSubscription();
    }

    private void LateUpdate()
    {
        if (GunParent == null)
        {
            return;
        }

        if (!hasBaseLocalPos)
        {
            baseGunParentLocalPos = GunParent.localPosition;
            hasBaseLocalPos = true;
        }

        float dt = Time.deltaTime;
        currentPitchKick = Mathf.Lerp(currentPitchKick, 0f, dt * RecoilRecoverySpeed);
        currentYawKick = Mathf.Lerp(currentYawKick, 0f, dt * RecoilRecoverySpeed);
        currentZKickback = Mathf.Lerp(currentZKickback, 0f, dt * RecoilRecoverySpeed);

        GunParent.localRotation = GunParent.localRotation * Quaternion.Euler(-currentPitchKick, currentYawKick, 0f);
        GunParent.localPosition = baseGunParentLocalPos + new Vector3(0f, 0f, -currentZKickback);
    }

    private void SyncGunSubscription()
    {
        GunScriptableObject active = GunSelector != null ? GunSelector.ActiveGun : null;
        if (active == subscribedGun)
        {
            return;
        }

        UnsubscribeGun();
        subscribedGun = active;
        wasReloading = false;

        if (subscribedGun != null)
        {
            subscribedGun.OnFired += HandleGunFired;
            subscribedGun.OnDryFire += HandleDryFire;
            subscribedGun.OnReloadStateChanged += HandleReloadStateChanged;
            subscribedGun.OnTargetHit += HandleTargetHit;
        }
    }

    private void UnsubscribeGun()
    {
        if (subscribedGun != null)
        {
            subscribedGun.OnFired -= HandleGunFired;
            subscribedGun.OnDryFire -= HandleDryFire;
            subscribedGun.OnReloadStateChanged -= HandleReloadStateChanged;
            subscribedGun.OnTargetHit -= HandleTargetHit;
            subscribedGun = null;
        }
    }

    private void HandleGunFired()
    {
        if (subscribedGun == null)
        {
            return;
        }

        float kick = subscribedGun.ShootConfig != null ? subscribedGun.ShootConfig.RecoilKick : 1.5f;
        currentPitchKick = Mathf.Min(MaxPitchKick, currentPitchKick + kick * 1.4f);
        currentYawKick += Random.Range(-kick * 0.35f, kick * 0.35f);
        currentZKickback = Mathf.Min(0.22f, currentZKickback + kick * 0.025f);

        AudioClip clip = subscribedGun.ShootConfig != null && subscribedGun.ShootConfig.FireClip != null
            ? subscribedGun.ShootConfig.FireClip
            : GetOrCreateFireClip(subscribedGun.Type);
        PlayClip(clip, 1f, Random.Range(0.95f, 1.05f));
    }

    private void HandleDryFire()
    {
        AudioClip clip = subscribedGun != null && subscribedGun.ShootConfig != null && subscribedGun.ShootConfig.EmptyClip != null
            ? subscribedGun.ShootConfig.EmptyClip
            : GetOrCreateEmptyClip();
        PlayClip(clip, 0.7f, 1f);
    }

    private void HandleReloadStateChanged(bool isReloading, float progress)
    {
        if (isReloading && !wasReloading)
        {
            AudioClip clip = subscribedGun != null && subscribedGun.ShootConfig != null && subscribedGun.ShootConfig.ReloadClip != null
                ? subscribedGun.ShootConfig.ReloadClip
                : GetOrCreateReloadClip();
            PlayClip(clip, 0.75f, 1f);
        }

        wasReloading = isReloading;
    }

    private void HandleTargetHit(RaycastHit hit, float damage)
    {
        PlayClip(GetOrCreateHitTickClip(), 0.55f, 1.05f);
    }

    private void HandlePlayerDamaged(float amount, Vector3 hitPoint, Vector3 hitDir)
    {
        PlayClip(GetOrCreateHurtClip(), 0.85f, Random.Range(0.95f, 1.05f));
    }

    private void PlayClip(AudioClip clip, float volumeScale, float pitch)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, AudioVolume * volumeScale);
        }
    }

    private AudioClip GetOrCreateFireClip(GunType type)
    {
        if (generatedFireClips.TryGetValue(type, out AudioClip existing) && existing != null)
        {
            return existing;
        }

        float duration;
        float baseFreq;
        float decay;

        switch (type)
        {
            case GunType.Shotgun:
                duration = 0.24f; baseFreq = 95f; decay = 11f;
                break;
            case GunType.Sniper:
                duration = 0.30f; baseFreq = 260f; decay = 9f;
                break;
            case GunType.Rifle:
                duration = 0.11f; baseFreq = 185f; decay = 24f;
                break;
            case GunType.HandCannon:
            default:
                duration = 0.18f; baseFreq = 150f; decay = 15f;
                break;
        }

        AudioClip clip = SynthesizeToneNoise($"Fire_{type}", duration, baseFreq, decay, noiseMix: 0.72f);
        generatedFireClips[type] = clip;
        return clip;
    }

    private AudioClip GetOrCreateReloadClip()
    {
        if (generatedReloadClip == null)
        {
            generatedReloadClip = SynthesizeToneNoise("Reload", 0.14f, 620f, 22f, noiseMix: 0.35f);
        }

        return generatedReloadClip;
    }

    private AudioClip GetOrCreateEmptyClip()
    {
        if (generatedEmptyClip == null)
        {
            generatedEmptyClip = SynthesizeToneNoise("DryFire", 0.06f, 920f, 45f, noiseMix: 0.25f);
        }

        return generatedEmptyClip;
    }

    private AudioClip GetOrCreateHitTickClip()
    {
        if (generatedHitTickClip == null)
        {
            generatedHitTickClip = SynthesizeToneNoise("HitTick", 0.05f, 1350f, 55f, noiseMix: 0.15f);
        }

        return generatedHitTickClip;
    }

    private AudioClip GetOrCreateHurtClip()
    {
        if (generatedHurtClip == null)
        {
            generatedHurtClip = SynthesizeToneNoise("PlayerHurt", 0.18f, 110f, 14f, noiseMix: 0.6f);
        }

        return generatedHurtClip;
    }

    private static AudioClip SynthesizeToneNoise(string clipName, float duration, float startFreq, float decayRate, float noiseMix)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];

        uint seed = 0x1234567u;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * decayRate);
            float freq = Mathf.Lerp(startFreq, startFreq * 0.35f, t / duration);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t);

            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed & 0xFFFF) / 32768f) - 1f;

            samples[i] = Mathf.Clamp((tone * (1f - noiseMix) + noise * noiseMix) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
