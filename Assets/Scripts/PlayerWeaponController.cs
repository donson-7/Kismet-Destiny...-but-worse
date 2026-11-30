
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWeaponController : MonoBehaviour
{
    public Weapon equippedWeapon;

    private bool warnedAboutMissingWeapon;

    private void Awake()
    {
        Debug.Log("PlayerWeaponController is active on " + name, this);
    }

    private void Update()
    {
        if (equippedWeapon == null)
        {
            if (!warnedAboutMissingWeapon)
            {
                Debug.LogError("PlayerWeaponController: No equipped weapon is assigned.", this);
                warnedAboutMissingWeapon = true;
            }

            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
                Debug.Log("Shooting input detected: " + equippedWeapon.name, this);

            equippedWeapon.TryShoot();
        }

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            equippedWeapon.Reload();
        }
    }

    public void EquipWeapon(Weapon newWeapon)
    {
        equippedWeapon = newWeapon;
    }
}