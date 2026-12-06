using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

[CreateAssetMenu(fileName = "Gun", menuName = "Guns/Gun")]
public class GunScriptableObject : ScriptableObject
{
    public GunType Type;
    public string Name;
    public GameObject ModelPrefab;
    public Vector3 SpawnPoint;
    public Vector3 SpawnRotation;
    public ShootConfig ShootConfig;
    public TrailConfig TrailConfig;

    private MonoBehaviour ActiveMonoBehaviour;
    private GameObject Model;
    private float LastShootTime;
    private ParticleSystem ShootSystem;
    private ObjectPool<TrailRenderer> TrailPool;

    private int currentAmmo = -1;
    private bool isReloading;
    private float reloadProgress;
    private float lastDryFireTime;
    private Coroutine reloadCoroutine;

    public bool IsSpawned => Model != null;
    public bool IsModelActive => Model != null && Model.activeSelf;
    public int MaxAmmo => ShootConfig != null ? Mathf.Max(1, ShootConfig.MagazineSize) : 0;
    public int CurrentAmmo => currentAmmo < 0 ? MaxAmmo : currentAmmo;
    public bool IsReloading => isReloading;
    public float ReloadProgress => reloadProgress;

    public event Action<int, int> OnAmmoChanged;
    public event Action<bool, float> OnReloadStateChanged;
    public event Action<RaycastHit, float> OnTargetHit;
    public event Action OnFired;
    public event Action OnDryFire;

    public void InitializeAmmo()
    {
        currentAmmo = MaxAmmo;
        isReloading = false;
        reloadProgress = 0f;
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
        OnReloadStateChanged?.Invoke(false, 0f);
    }

    public void Spawn(Transform Parent, MonoBehaviour ActiveMonoBehaviour)
    {
        if (ModelPrefab == null || Parent == null || ActiveMonoBehaviour == null || ShootConfig == null || TrailConfig == null)
        {
            Debug.LogError($"Gun '{Name}' cannot spawn because required references are missing.");
            return;
        }

        if (Model != null) Despawn();

        this.ActiveMonoBehaviour = ActiveMonoBehaviour;
        LastShootTime = 0f;
        TrailPool = new ObjectPool<TrailRenderer>(CreateTrail, actionOnDestroy: t => { if (t != null) DestroyObj(t.gameObject); });
        if (currentAmmo < 0) InitializeAmmo();

        Model = Instantiate(ModelPrefab);
        Model.transform.SetParent(Parent, false);
        Model.transform.localPosition = SpawnPoint;
        Model.transform.localRotation = Quaternion.Euler(SpawnRotation);
        ShootSystem = Model.GetComponentInChildren<ParticleSystem>();
        if (ShootSystem == null) Debug.LogError($"Gun '{Name}' ModelPrefab '{ModelPrefab.name}' has no ParticleSystem.");
    }

    public void SetModelActive(bool isActive)
    {
        if (!isActive) CancelReload();
        if (Model != null) Model.SetActive(isActive);
    }

    public void Despawn()
    {
        CancelReload();
        DestroyObj(Model);
        Model = null;
        ShootSystem = null;
        ActiveMonoBehaviour = null;
        ObjectPool<TrailRenderer> pool = TrailPool;
        TrailPool = null;
        pool?.Clear();
    }

    public bool StartReload()
    {
        if (ActiveMonoBehaviour == null || ShootConfig == null || isReloading || CurrentAmmo >= MaxAmmo) return false;
        reloadCoroutine = ActiveMonoBehaviour.StartCoroutine(ReloadRoutine());
        return true;
    }

    public void CancelReload()
    {
        if (reloadCoroutine != null && ActiveMonoBehaviour != null) ActiveMonoBehaviour.StopCoroutine(reloadCoroutine);
        reloadCoroutine = null;
        if (!isReloading && reloadProgress <= 0f) return;
        isReloading = false;
        reloadProgress = 0f;
        OnReloadStateChanged?.Invoke(false, 0f);
    }

    public void Shoot()
    {
        if (ShootSystem == null || ActiveMonoBehaviour == null || ShootConfig == null || TrailConfig == null) return;
        if (isReloading) return;
        if (currentAmmo < 0) currentAmmo = MaxAmmo;

        if (currentAmmo <= 0)
        {
            if (Time.time > lastDryFireTime + 0.25f) { lastDryFireTime = Time.time; OnDryFire?.Invoke(); }
            StartReload();
            return;
        }

        if (Time.time <= ShootConfig.FireRate + LastShootTime) return;

        LastShootTime = Time.time;
        currentAmmo = Mathf.Max(0, currentAmmo - 1);
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
        ShootSystem.Play();
        OnFired?.Invoke();

        int pellets = Mathf.Max(1, ShootConfig.PelletsPerShot);
        for (int i = 0; i < pellets; i++)
        {
            Vector3 dir = (ShootSystem.transform.forward + new Vector3(
                Random.Range(-ShootConfig.Spread.x, ShootConfig.Spread.x),
                Random.Range(-ShootConfig.Spread.y, ShootConfig.Spread.y),
                Random.Range(-ShootConfig.Spread.z, ShootConfig.Spread.z))).normalized;

            Vector3 start = ShootSystem.transform.position;
            Vector3 end = start + dir * TrailConfig.MissDistance;
            if (Physics.Raycast(start, dir, out RaycastHit hit, float.MaxValue, ShootConfig.HitMask))
            {
                end = hit.point;
                IDamageable target = hit.collider != null ? hit.collider.GetComponentInParent<IDamageable>() : null;
                if (target != null && !target.IsDead)
                {
                    target.TakeDamage(Mathf.Max(0f, ShootConfig.BaseDamage), hit.point, dir);
                    OnTargetHit?.Invoke(hit, ShootConfig.BaseDamage);
                }
            }

            ActiveMonoBehaviour.StartCoroutine(PlayTrail(start, end));
        }
    }

    private IEnumerator ReloadRoutine()
    {
        isReloading = true;
        reloadProgress = 0f;
        OnReloadStateChanged?.Invoke(true, 0f);

        float duration = Mathf.Max(0.1f, ShootConfig.ReloadDuration);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            reloadProgress = Mathf.Clamp01(elapsed / duration);
            OnReloadStateChanged?.Invoke(true, reloadProgress);
            yield return null;
        }

        currentAmmo = MaxAmmo;
        isReloading = false;
        reloadProgress = 0f;
        reloadCoroutine = null;
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
        OnReloadStateChanged?.Invoke(false, 0f);
    }

    private IEnumerator PlayTrail(Vector3 start, Vector3 end)
    {
        ObjectPool<TrailRenderer> ownerPool = TrailPool;
        TrailRenderer instance = ownerPool?.Get();
        if (instance == null) yield break;

        instance.gameObject.SetActive(true);
        instance.transform.position = start;
        yield return null;
        if (instance == null) yield break;

        instance.emitting = true;
        float dist = Vector3.Distance(start, end);
        float remaining = dist;
        while (remaining > 0f && instance != null && TrailConfig != null)
        {
            instance.transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(1f - remaining / dist));
            remaining -= TrailConfig.SimulationSpeed * Time.deltaTime;
            yield return null;
        }

        if (instance == null) yield break;
        instance.transform.position = end;
        yield return new WaitForSeconds(TrailConfig != null ? TrailConfig.Duration : 0f);
        yield return null;
        if (instance == null) yield break;

        instance.emitting = false;
        instance.gameObject.SetActive(false);
        if (ownerPool == TrailPool && TrailPool != null) ownerPool.Release(instance);
        else DestroyObj(instance.gameObject);
    }

    private TrailRenderer CreateTrail()
    {
        TrailRenderer trail = new GameObject("Bullet Trail").AddComponent<TrailRenderer>();
        trail.colorGradient = TrailConfig.Color;
        trail.material = TrailConfig.Material;
        trail.widthCurve = TrailConfig.WidthCurve;
        trail.time = TrailConfig.Duration;
        trail.minVertexDistance = TrailConfig.MinVertexDistance;
        trail.emitting = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return trail;
    }

    private static void DestroyObj(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }
}
