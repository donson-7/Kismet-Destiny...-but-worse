using UnityEngine;

public class HandCannon : Weapon
{
    public Camera playerCamera;

    protected override void Fire()
    {
        if (playerCamera == null)
        {
            Debug.LogError("HandCannon: playerCamera is not assigned.", this);
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(ray, out RaycastHit hit, range))
        {
            Debug.Log("Hand Cannon hit: " + hit.collider.name);

            TargetHealth target =
                hit.collider.GetComponent<TargetHealth>();

            if (target != null)
            {
                target.TakeDamage(damage);
            }
        }

        Debug.Log("BOOM! Hand Cannon fired!");
    }
}
