
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWeaponController : MonoBehaviour
{
    public Weapon equippedWeapon;

    private void Update()
    {
        if (equippedWeapon == null)
            return;

        if (Mouse.current.leftButton.isPressed)
        {
            equippedWeapon.TryShoot();
        }

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            equippedWeapon.Reload();
        }
    }

    public void EquipWeapon(Weapon newWeapon)
    {
        equippedWeapon = newWeapon;
    }
}