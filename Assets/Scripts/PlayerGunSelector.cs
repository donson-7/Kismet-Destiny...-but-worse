using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class PlayerGunSelector : MonoBehaviour
{
    [SerializeField] private GunType Gun;
    [SerializeField] private Transform GunParent;
    [SerializeField] private List<GunScriptableObject> Guns = new List<GunScriptableObject>();

    [Header("Inventory")]
    [SerializeField, Min(1)] private int EquippedSlotCount = 3;
    [SerializeField, Min(0)] private int MaxInventorySize = 20;
    [SerializeField] private bool AutoEquipStartingGuns = true;

    [Header("Aim & Systems")]
    [SerializeField] private bool FollowCameraPitch = true;
    [SerializeField] private bool AimTowardsCrosshair = true;
    [SerializeField, Min(1f)] private float DefaultAimDistance = 100f;
    [SerializeField] private bool EnableCanvasHUD = true;
    [SerializeField] private bool EnableWeaponFeedback = true;
    [SerializeField] private bool EnablePlayerHealth = true;
    [SerializeField] private bool SpawnSandboxTargetsAndPickups = true;

    [Space, Header("Runtime Filled")]
    public GunScriptableObject ActiveGun;

    private WeaponInventory inventory;
    private bool isInitialized;
    private Transform aimSource;

    public WeaponInventory Inventory { get { EnsureInitialized(); return inventory; } }
    public WeaponInstance ActiveWeaponInstance => Inventory.ActiveWeapon;
    public IReadOnlyList<GunScriptableObject> StartingGuns => Guns;
    public Transform GunParentTransform => GunParent;

    private void Awake() => EnsureInitialized();

    private void Start()
    {
        SetupAimPivot();
        InitializeStartingLoadout();

        if (EnablePlayerHealth) { EnsureComponent<Health>(); EnsureComponent<PlayerHealthController>(); }
        if (EnableWeaponFeedback) EnsureComponent<WeaponFeedbackController>();
        if (EnableCanvasHUD) EnsureComponent<PlayerHUD>();
        if (SpawnSandboxTargetsAndPickups) EnsureComponent<LooterShooterSandboxSpawner>();
    }

    private void LateUpdate()
    {
        if (!AimTowardsCrosshair || GunParent == null) return;
        Transform aim = aimSource != null ? aimSource : Camera.main?.transform;
        if (aim == null) return;

        LayerMask mask = ActiveGun?.ShootConfig != null ? ActiveGun.ShootConfig.HitMask : (LayerMask)Physics.DefaultRaycastLayers;
        Vector3 target = aim.position + aim.forward * DefaultAimDistance;
        if (Physics.Raycast(aim.position, aim.forward, out RaycastHit hit, DefaultAimDistance, mask, QueryTriggerInteraction.Ignore) && hit.distance > 1.5f)
            target = hit.point;

        Vector3 dir = target - GunParent.position;
        if (dir.sqrMagnitude > 0.0001f) GunParent.rotation = Quaternion.LookRotation(dir.normalized, aim.up);
    }

    private void OnDestroy()
    {
        if (!isInitialized || inventory == null) return;
        inventory.OnActiveWeaponChanged -= HandleActiveChanged;
        inventory.OnWeaponUnequipped -= HandleUnequipped;
        inventory.OnWeaponRemoved -= HandleRemoved;
        for (int i = 0; i < inventory.Weapons.Count; i++) inventory.Weapons[i].ReleaseRuntimeResources();
    }

    public WeaponInstance AddWeapon(GunScriptableObject def, bool autoEquip = false)
    {
        WeaponInstance w = Inventory.AddWeapon(def);
        if (w != null && autoEquip) Inventory.Equip(w);
        return w;
    }

    public bool PickupWeapon(WeaponInstance instance)
    {
        if (instance == null || !Inventory.AddWeapon(instance)) return false;
        if (Inventory.EquippedCount < Inventory.EquippedSlotCount) Inventory.Equip(instance);
        return true;
    }

    public WeaponPickup DropWeapon(WeaponInstance instance)
    {
        if (instance == null || !Inventory.RemoveWeapon(instance)) return null;
        Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        Vector3 pos = transform.position + (fwd.sqrMagnitude > 0.01f ? fwd : Vector3.forward) * 1.6f;
        if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, 1, QueryTriggerInteraction.Ignore)) pos = hit.point;
        return WeaponPickup.SpawnDrop(instance, pos);
    }

    public bool RemoveWeapon(WeaponInstance instance) => Inventory.RemoveWeapon(instance);
    public bool EquipWeapon(WeaponInstance instance, int slot = -1) => slot < 0 ? Inventory.Equip(instance) : Inventory.Equip(instance, slot);
    public bool UnequipSlot(int slot) => Inventory.UnequipSlot(slot);
    public bool UnequipWeapon(WeaponInstance instance) => Inventory.Unequip(instance);
    public bool SwitchToSlot(int slot) => Inventory.SwitchToSlot(slot);
    public bool SwitchNextWeapon() => Inventory.SwitchNext();
    public bool SwitchPreviousWeapon() => Inventory.SwitchPrevious();

    private void EnsureInitialized()
    {
        if (isInitialized) return;
        inventory = new WeaponInventory(Mathf.Max(1, EquippedSlotCount), MaxInventorySize);
        inventory.OnActiveWeaponChanged += HandleActiveChanged;
        inventory.OnWeaponUnequipped += HandleUnequipped;
        inventory.OnWeaponRemoved += HandleRemoved;
        isInitialized = true;
    }

    private void SetupAimPivot()
    {
        FirstPersonController fps = GetComponentInParent<FirstPersonController>();
        aimSource = fps != null && fps.CinemachineCameraTarget != null ? fps.CinemachineCameraTarget.transform : Camera.main?.transform;
        if (FollowCameraPitch && GunParent != null && aimSource != null && !GunParent.IsChildOf(aimSource))
            GunParent.SetParent(aimSource, true);
    }

    private void InitializeStartingLoadout()
    {
        EnsureInitialized();
        if (Guns == null || Guns.Count == 0) return;
        WeaponInstance preferred = null;

        for (int i = 0; i < Guns.Count; i++)
        {
            if (Guns[i] == null) continue;
            WeaponInstance added = inventory.AddWeapon(Guns[i]);
            if (added == null) continue;
            if (preferred == null && added.Type == Gun) preferred = added;
            if (AutoEquipStartingGuns && inventory.EquippedCount < inventory.EquippedSlotCount) inventory.Equip(added);
        }

        if (preferred != null)
        {
            int slot = inventory.GetSlotIndex(preferred);
            if (slot == -1) { inventory.Equip(preferred, 0); slot = 0; }
            inventory.SwitchToSlot(slot);
        }
        else if (inventory.Weapons.Count > 0)
        {
            Debug.LogWarning($"No GunScriptableObject found for GunType: {Gun}");
        }
    }

    private void HandleActiveChanged(WeaponInstance prev, WeaponInstance curr)
    {
        if (prev != null && inventory.IsEquipped(prev)) prev.SetActive(false);
        if (curr != null)
        {
            if (!curr.IsSpawned) curr.Spawn(GunParent, this);
            else curr.SetActive(true);
            ActiveGun = curr.RuntimeGun;
        }
        else ActiveGun = null;
    }

    private void HandleUnequipped(WeaponInstance w, int _) { if (w != null && !inventory.IsEquipped(w)) w.Despawn(); }
    private void HandleRemoved(WeaponInstance w) => w?.ReleaseRuntimeResources();
    private void EnsureComponent<T>() where T : Component { if (!TryGetComponent<T>(out _)) gameObject.AddComponent<T>(); }
}
