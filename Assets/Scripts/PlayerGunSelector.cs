using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class PlayerGunSelector : MonoBehaviour
{
    [SerializeField]
    private GunType Gun;
    [SerializeField]
    private Transform GunParent;
    [SerializeField]
    private List<GunScriptableObject> Guns = new List<GunScriptableObject>();

    [Header("Inventory Settings")]
    [SerializeField, Min(1)]
    private int EquippedSlotCount = 3;
    [SerializeField, Min(0)]
    private int MaxInventorySize = 20;
    [SerializeField]
    private bool AutoEquipStartingGuns = true;

    [Header("Aim")]
    [SerializeField]
    private bool FollowCameraPitch = true;
    [SerializeField]
    private bool AimTowardsCrosshair = true;
    [SerializeField, Min(1f)]
    private float DefaultAimDistance = 100f;

    [Header("HUD & Sandbox")]
    [SerializeField]
    private bool EnableCanvasHUD = true;
    [SerializeField]
    private bool EnableWeaponFeedback = true;
    [SerializeField]
    private bool EnablePlayerHealth = true;
    [SerializeField]
    private bool SpawnSandboxTargetsAndPickups = true;

    [Space]
    [Header("Runtime Filled")]
    public GunScriptableObject ActiveGun;

    private WeaponInventory inventory;
    private bool isInitialized;
    private Transform aimSourceTransform;

    public WeaponInventory Inventory
    {
        get
        {
            EnsureInventoryInitialized();
            return inventory;
        }
    }

    public WeaponInstance ActiveWeaponInstance => Inventory.ActiveWeapon;
    public IReadOnlyList<GunScriptableObject> StartingGuns => Guns;
    public Transform GunParentTransform => GunParent;

    private void Awake()
    {
        EnsureInventoryInitialized();
    }

    private void Start()
    {
        SetupAimPivot();
        InitializeStartingLoadout();
        EnsureHUDAndSandbox();
    }

    private void LateUpdate()
    {
        UpdateGunAimTowardsCrosshair();
    }

    private void OnDestroy()
    {
        if (!isInitialized || inventory == null)
        {
            return;
        }

        inventory.OnActiveWeaponChanged -= HandleActiveWeaponChanged;
        inventory.OnWeaponUnequipped -= HandleWeaponUnequipped;
        inventory.OnWeaponRemoved -= HandleWeaponRemoved;

        for (int i = 0; i < inventory.Weapons.Count; i++)
        {
            inventory.Weapons[i].ReleaseRuntimeResources();
        }
    }

    public WeaponInstance AddWeapon(GunScriptableObject gunDefinition, bool autoEquip = false)
    {
        WeaponInstance instance = Inventory.AddWeapon(gunDefinition);
        if (instance != null && autoEquip)
        {
            Inventory.Equip(instance);
        }

        return instance;
    }

    /// <summary>
    /// Adds an existing <see cref="WeaponInstance"/> (e.g. rolled world loot) to the inventory
    /// and auto-equips it if a loadout slot is free.
    /// </summary>
    public bool PickupWeapon(WeaponInstance instance)
    {
        if (instance == null || !Inventory.AddWeapon(instance))
        {
            return false;
        }

        if (Inventory.EquippedCount < Inventory.EquippedSlotCount)
        {
            Inventory.Equip(instance);
        }

        return true;
    }

    /// <summary>
    /// Removes a weapon from the inventory and drops it into the world as a <see cref="WeaponPickup"/>.
    /// </summary>
    public WeaponPickup DropWeapon(WeaponInstance instance)
    {
        if (instance == null || !Inventory.RemoveWeapon(instance))
        {
            return null;
        }

        Vector3 forward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = Vector3.forward;
        }

        Vector3 dropPos = transform.position + forward * 1.6f;
        if (Physics.Raycast(dropPos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, 1, QueryTriggerInteraction.Ignore))
        {
            dropPos = hit.point;
        }

        return WeaponPickup.SpawnDrop(instance, dropPos);
    }

    public bool RemoveWeapon(WeaponInstance instance)
    {
        return Inventory.RemoveWeapon(instance);
    }

    public bool EquipWeapon(WeaponInstance instance, int slotIndex = -1)
    {
        return slotIndex < 0
            ? Inventory.Equip(instance)
            : Inventory.Equip(instance, slotIndex);
    }

    public bool UnequipSlot(int slotIndex)
    {
        return Inventory.UnequipSlot(slotIndex);
    }

    public bool UnequipWeapon(WeaponInstance instance)
    {
        return Inventory.Unequip(instance);
    }

    public bool SwitchToSlot(int slotIndex)
    {
        return Inventory.SwitchToSlot(slotIndex);
    }

    public bool SwitchNextWeapon()
    {
        return Inventory.SwitchNext();
    }

    public bool SwitchPreviousWeapon()
    {
        return Inventory.SwitchPrevious();
    }

    private void EnsureInventoryInitialized()
    {
        if (isInitialized)
        {
            return;
        }

        inventory = new WeaponInventory(Mathf.Max(1, EquippedSlotCount), MaxInventorySize);
        inventory.OnActiveWeaponChanged += HandleActiveWeaponChanged;
        inventory.OnWeaponUnequipped += HandleWeaponUnequipped;
        inventory.OnWeaponRemoved += HandleWeaponRemoved;
        isInitialized = true;
    }

    private void SetupAimPivot()
    {
        FirstPersonController fpsController = GetComponentInParent<FirstPersonController>();
        if (fpsController != null && fpsController.CinemachineCameraTarget != null)
        {
            aimSourceTransform = fpsController.CinemachineCameraTarget.transform;
        }
        else if (Camera.main != null)
        {
            aimSourceTransform = Camera.main.transform;
        }

        if (FollowCameraPitch && GunParent != null && aimSourceTransform != null &&
            !GunParent.IsChildOf(aimSourceTransform))
        {
            GunParent.SetParent(aimSourceTransform, true);
        }
    }

    private void UpdateGunAimTowardsCrosshair()
    {
        if (!AimTowardsCrosshair || GunParent == null)
        {
            return;
        }

        Transform aimTransform = aimSourceTransform;
        if (aimTransform == null && Camera.main != null)
        {
            aimTransform = Camera.main.transform;
        }

        if (aimTransform == null)
        {
            return;
        }

        LayerMask hitMask = ActiveGun != null && ActiveGun.ShootConfig != null
            ? ActiveGun.ShootConfig.HitMask
            : (LayerMask)Physics.DefaultRaycastLayers;

        Vector3 targetPoint = aimTransform.position + (aimTransform.forward * DefaultAimDistance);
        if (Physics.Raycast(
            aimTransform.position,
            aimTransform.forward,
            out RaycastHit hit,
            DefaultAimDistance,
            hitMask,
            QueryTriggerInteraction.Ignore) && hit.distance > 1.5f)
        {
            targetPoint = hit.point;
        }

        Vector3 aimDirection = targetPoint - GunParent.position;
        if (aimDirection.sqrMagnitude > 0.0001f)
        {
            GunParent.rotation = Quaternion.LookRotation(aimDirection.normalized, aimTransform.up);
        }
    }

    private void EnsureHUDAndSandbox()
    {
        if (EnablePlayerHealth)
        {
            if (!TryGetComponent<Health>(out _))
            {
                gameObject.AddComponent<Health>();
            }

            if (!TryGetComponent<PlayerHealthController>(out _))
            {
                gameObject.AddComponent<PlayerHealthController>();
            }
        }

        if (EnableWeaponFeedback && !TryGetComponent<WeaponFeedbackController>(out _))
        {
            gameObject.AddComponent<WeaponFeedbackController>();
        }

        if (EnableCanvasHUD && !TryGetComponent<PlayerHUD>(out _))
        {
            gameObject.AddComponent<PlayerHUD>();
        }

        if (SpawnSandboxTargetsAndPickups && !TryGetComponent<LooterShooterSandboxSpawner>(out _))
        {
            gameObject.AddComponent<LooterShooterSandboxSpawner>();
        }
    }

    private void InitializeStartingLoadout()
    {
        EnsureInventoryInitialized();

        if (Guns == null || Guns.Count == 0)
        {
            return;
        }

        WeaponInstance preferredWeapon = null;

        for (int i = 0; i < Guns.Count; i++)
        {
            GunScriptableObject gunDef = Guns[i];
            if (gunDef == null)
            {
                continue;
            }

            WeaponInstance added = inventory.AddWeapon(gunDef);
            if (added == null)
            {
                continue;
            }

            if (preferredWeapon == null && added.Type == Gun)
            {
                preferredWeapon = added;
            }

            if (AutoEquipStartingGuns && inventory.EquippedCount < inventory.EquippedSlotCount)
            {
                inventory.Equip(added);
            }
        }

        if (preferredWeapon != null)
        {
            int preferredSlot = inventory.GetSlotIndex(preferredWeapon);
            if (preferredSlot == -1)
            {
                inventory.Equip(preferredWeapon, 0);
                preferredSlot = 0;
            }

            inventory.SwitchToSlot(preferredSlot);
        }
        else if (inventory.Weapons.Count > 0)
        {
            Debug.LogWarning($"No GunScriptableObject found for GunType: {Gun}");
        }
    }

    private void HandleActiveWeaponChanged(WeaponInstance previousWeapon, WeaponInstance currentWeapon)
    {
        if (previousWeapon != null && inventory.IsEquipped(previousWeapon))
        {
            previousWeapon.SetActive(false);
        }

        if (currentWeapon != null)
        {
            if (!currentWeapon.IsSpawned)
            {
                currentWeapon.Spawn(GunParent, this);
            }
            else
            {
                currentWeapon.SetActive(true);
            }

            ActiveGun = currentWeapon.RuntimeGun;
        }
        else
        {
            ActiveGun = null;
        }
    }

    private void HandleWeaponUnequipped(WeaponInstance weapon, int slotIndex)
    {
        if (weapon != null && !inventory.IsEquipped(weapon))
        {
            weapon.Despawn();
        }
    }

    private void HandleWeaponRemoved(WeaponInstance weapon)
    {
        if (weapon != null)
        {
            weapon.ReleaseRuntimeResources();
        }
    }
}
