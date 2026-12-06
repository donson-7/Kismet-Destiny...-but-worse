using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class PlayerAction : MonoBehaviour
{
    private static readonly Key[] SlotKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3,
        Key.Digit4, Key.Digit5, Key.Digit6,
        Key.Digit7, Key.Digit8, Key.Digit9
    };

    [SerializeField]
    private PlayerGunSelector GunSelector;
    [SerializeField]
    private bool EnableNumberKeySwitch = true;
    [SerializeField]
    private bool EnableScrollWheelSwitch = true;
    [SerializeField]
    private Key ReloadKey = Key.R;
    [SerializeField]
    private Key InteractKey = Key.E;
    [SerializeField]
    private Key DropWeaponKey = Key.G;
    [SerializeField, Min(0.5f)]
    private float PickupInteractRange = 3.5f;

    public bool IsCombatInputEnabled { get; set; } = true;
    public WeaponPickup FocusedPickup { get; private set; }

    // Update is called once per frame
    void Update()
    {
        UpdateFocusedPickup();

        if (!IsCombatInputEnabled)
        {
            return;
        }

        HandleWeaponSwitchInput();
        HandleReloadAndPickupInput();

        if (Mouse.current != null && GunSelector != null &&
            Mouse.current.leftButton.isPressed && GunSelector.ActiveGun != null)
        {
            GunSelector.ActiveGun.Shoot();
        }
    }

    private void HandleWeaponSwitchInput()
    {
        if (GunSelector == null)
        {
            return;
        }

        if (EnableNumberKeySwitch && Keyboard.current != null)
        {
            int maxSlotKeys = Mathf.Min(SlotKeys.Length, GunSelector.Inventory.EquippedSlotCount);
            for (int i = 0; i < maxSlotKeys; i++)
            {
                if (Keyboard.current[SlotKeys[i]].wasPressedThisFrame)
                {
                    GunSelector.SwitchToSlot(i);
                    return;
                }
            }
        }

        if (EnableScrollWheelSwitch && Mouse.current != null)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (scrollY > 0.01f)
            {
                GunSelector.SwitchNextWeapon();
            }
            else if (scrollY < -0.01f)
            {
                GunSelector.SwitchPreviousWeapon();
            }
        }
    }

    private void HandleReloadAndPickupInput()
    {
        if (Keyboard.current == null || GunSelector == null)
        {
            return;
        }

        if (Keyboard.current[ReloadKey].wasPressedThisFrame && GunSelector.ActiveGun != null)
        {
            GunSelector.ActiveGun.StartReload();
        }

        if (Keyboard.current[InteractKey].wasPressedThisFrame && FocusedPickup != null)
        {
            FocusedPickup.TryCollect(GunSelector);
            FocusedPickup = null;
        }

        if (Keyboard.current[DropWeaponKey].wasPressedThisFrame && GunSelector.ActiveWeaponInstance != null)
        {
            GunSelector.DropWeapon(GunSelector.ActiveWeaponInstance);
        }
    }

    private void UpdateFocusedPickup()
    {
        FocusedPickup = null;

        Collider[] nearby = Physics.OverlapSphere(
            transform.position + Vector3.up * 0.8f,
            PickupInteractRange,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide);

        if (nearby == null || nearby.Length == 0)
        {
            return;
        }

        Transform viewTransform = Camera.main != null ? Camera.main.transform : transform;
        float bestScore = float.MaxValue;

        for (int i = 0; i < nearby.Length; i++)
        {
            if (nearby[i] == null)
            {
                continue;
            }

            WeaponPickup pickup = nearby[i].GetComponentInParent<WeaponPickup>();
            if (pickup == null)
            {
                continue;
            }

            Vector3 toPickup = pickup.transform.position - viewTransform.position;
            float distance = toPickup.magnitude;
            float anglePenalty = Vector3.Angle(viewTransform.forward, toPickup.normalized) * 0.04f;
            float score = distance + anglePenalty;

            if (score < bestScore)
            {
                bestScore = score;
                FocusedPickup = pickup;
            }
        }
    }
}
