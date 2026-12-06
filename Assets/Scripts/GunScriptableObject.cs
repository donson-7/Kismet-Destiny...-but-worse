using System;
using System.Collections;
using Unity.VisualScripting;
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
        if (ModelPrefab == null)
        {
            Debug.LogError($"Gun '{Name}' has no ModelPrefab assigned.");
            return;
        }

        if (Parent == null)
        {
            Debug.LogError($"Gun '{Name}' has no parent Transform assigned.");
            return;
        }

        if (ActiveMonoBehaviour == null)
        {
            Debug.LogError($"Gun '{Name}' has no active MonoBehaviour assigned.");
            return;
        }

        if (ShootConfig == null)
        {
            Debug.LogError($"Gun '{Name}' has no ShootConfig assigned.");
            return;
        }

        if (TrailConfig == null)
        {
            Debug.LogError($"Gun '{Name}' has no TrailConfig assigned.");
            return;
        }

        if (Model != null)
        {
            Despawn();
        }

        this.ActiveMonoBehaviour = ActiveMonoBehaviour;
        LastShootTime = 0; // in editor this will not be properly reset, in build it's fine
        TrailPool = new ObjectPool<TrailRenderer>(CreateTrail, actionOnDestroy: DestroyTrail);

        if (currentAmmo < 0)
        {
            InitializeAmmo();
        }

        Model = Instantiate(ModelPrefab);
        Model.transform.SetParent(Parent, false);
        Model.transform.localPosition = SpawnPoint;
        Model.transform.localRotation = Quaternion.Euler(SpawnRotation);

        ShootSystem = Model.GetComponentInChildren<ParticleSystem>();

        if (ShootSystem == null)
        {
            Debug.LogError(
                $"Gun '{Name}' ModelPrefab '{ModelPrefab.name}' has no ParticleSystem. " +
                "Add a ParticleSystem to the prefab or one of its children.");
        }
    }

    /// <summary>
    /// Shows or hides the spawned weapon model without destroying pooled resources.
    /// </summary>
    public void SetModelActive(bool isActive)
    {
        if (!isActive)
        {
            CancelReload();
        }

        if (Model != null)
        {
            Model.SetActive(isActive);
        }
    }

    /// <summary>
    /// Despawns the weapon model and clears pooled trails for this runtime instance.
    /// </summary>
    public void Despawn()
    {
        CancelReload();

        if (Model != null)
        {
            DestroyUnityObject(Model);
            Model = null;
        }

        ShootSystem = null;
        ActiveMonoBehaviour = null;

        ObjectPool<TrailRenderer> poolToClear = TrailPool;
        TrailPool = null;
        poolToClear?.Clear();
    }

    public bool StartReload()
    {
        if (ActiveMonoBehaviour == null || ShootConfig == null || isReloading || CurrentAmmo >= MaxAmmo)
        {
            return false;
        }

        reloadCoroutine = ActiveMonoBehaviour.StartCoroutine(ReloadRoutine());
        return true;
    }

    public void CancelReload()
    {
        if (reloadCoroutine != null && ActiveMonoBehaviour != null)
        {
            ActiveMonoBehaviour.StopCoroutine(reloadCoroutine);
        }

        reloadCoroutine = null;
        if (isReloading || reloadProgress > 0f)
        {
            isReloading = false;
            reloadProgress = 0f;
            OnReloadStateChanged?.Invoke(false, 0f);
        }
    }

    public void Shoot()
    {
        if (ShootSystem == null || ActiveMonoBehaviour == null || ShootConfig == null || TrailConfig == null)
        {
            Debug.LogError($"Gun '{Name}' cannot shoot because it was not spawned or is missing configuration.");
            return;
        }

        if (isReloading)
        {
            return;
        }

        if (currentAmmo < 0)
        {
            currentAmmo = MaxAmmo;
        }

        if (currentAmmo <= 0)
        {
            if (Time.time > lastDryFireTime + 0.25f)
            {
                lastDryFireTime = Time.time;
                OnDryFire?.Invoke();
            }

            StartReload();
            return;
        }

        if (Time.time > ShootConfig.FireRate + LastShootTime)
        {
            LastShootTime = Time.time;
            currentAmmo = Mathf.Max(0, currentAmmo - 1);
            OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);

            ShootSystem.Play();
            OnFired?.Invoke();

            int pelletCount = Mathf.Max(1, ShootConfig.PelletsPerShot);
            for (int i = 0; i < pelletCount; i++)
            {
                Vector3 shootDirection = ShootSystem.transform.forward
                    + new Vector3(
                        Random.Range(
                            -ShootConfig.Spread.x,
                            ShootConfig.Spread.x
                        ),
                        Random.Range(
                            -ShootConfig.Spread.y,
                            ShootConfig.Spread.y
                        ),
                         Random.Range(
                            -ShootConfig.Spread.z,
                            ShootConfig.Spread.z
                        )
                    );
                shootDirection.Normalize();

                if (Physics.Raycast(
                    ShootSystem.transform.position,
                    shootDirection,
                    out RaycastHit hit,
                    float.MaxValue,
                    ShootConfig.HitMask
                    ))
                {
                    IDamageable damageable = hit.collider != null
                        ? hit.collider.GetComponentInParent<IDamageable>()
                        : null;
                    if (damageable != null && !damageable.IsDead)
                    {
                        float damage = Mathf.Max(0f, ShootConfig.BaseDamage);
                        damageable.TakeDamage(damage, hit.point, shootDirection);
                        OnTargetHit?.Invoke(hit, damage);
                    }

                    ActiveMonoBehaviour.StartCoroutine(
                        PlayTrail(
                            ShootSystem.transform.position,
                            hit.point,
                            hit
                        )
                    );
                }
                else
                {
                    ActiveMonoBehaviour.StartCoroutine(
                       PlayTrail(
                           ShootSystem.transform.position,
                           ShootSystem.transform.position + (shootDirection * TrailConfig.MissDistance),
                           new RaycastHit()
                       )
                   );
                }
            }
        }
    }

    private IEnumerator ReloadRoutine()
    {
        isReloading = true;
        reloadProgress = 0f;
        OnReloadStateChanged?.Invoke(true, 0f);

        float duration = ShootConfig != null ? Mathf.Max(0.1f, ShootConfig.ReloadDuration) : 1f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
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

    private IEnumerator PlayTrail(Vector3 StartPoint, Vector3 EndPoint, RaycastHit Hit)
    {
        ObjectPool<TrailRenderer> ownerPool = TrailPool;
        if (ownerPool == null)
        {
            yield break;
        }

        TrailRenderer instance = ownerPool.Get();
        if (instance == null)
        {
            yield break;
        }

        instance.gameObject.SetActive(true);
        instance.transform.position = StartPoint;
        yield return null; // avoid position carry-over from last frame if reused

        if (instance == null)
        {
            yield break;
        }

        instance.emitting = true;

        float distance = Vector3.Distance(StartPoint, EndPoint);
        float remainingDistance = distance;
        while (remainingDistance > 0 && instance != null && TrailConfig != null)
        {
            instance.transform.position = Vector3.Lerp(
                StartPoint,
                EndPoint,
                Mathf.Clamp01(1 - (remainingDistance / distance))
                );
            remainingDistance -= TrailConfig.SimulationSpeed * Time.deltaTime;

            yield return null;
        }

        if (instance == null)
        {
            yield break;
        }

        instance.transform.position = EndPoint;

        float duration = TrailConfig != null ? TrailConfig.Duration : 0f;
        yield return new WaitForSeconds(duration);
        yield return null;

        if (instance == null)
        {
            yield break;
        }

        instance.emitting = false;
        instance.gameObject.SetActive(false);

        if (ownerPool == TrailPool && TrailPool != null)
        {
            ownerPool.Release(instance);
        }
        else
        {
            DestroyUnityObject(instance.gameObject);
        }
    }

    private TrailRenderer CreateTrail()
    {
        GameObject instance = new GameObject("Bullet Trail");
        TrailRenderer trail = instance.AddComponent<TrailRenderer>();
        trail.colorGradient = TrailConfig.Color;
        trail.material = TrailConfig.Material;
        trail.widthCurve = TrailConfig.WidthCurve;
        trail.time = TrailConfig.Duration;
        trail.minVertexDistance = TrailConfig.MinVertexDistance;

        trail.emitting = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return trail;
    }

    private void DestroyTrail(TrailRenderer trail)
    {
        if (trail != null)
        {
            DestroyUnityObject(trail.gameObject);
        }
    }

    private static void DestroyUnityObject(Object obj)
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }
}
