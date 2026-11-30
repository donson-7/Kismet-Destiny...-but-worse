using UnityEngine;

public class HandCannon : Weapon
{
    public Camera playerCamera;

    protected override void Fire()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerCamera == null)
        {
            Debug.LogError("HandCannon: Assign a player camera or tag the camera as MainCamera.", this);
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(ray, out RaycastHit hit, range))
        {
            Debug.Log("Hand Cannon hit: " + hit.collider.name);

            TargetHealth target =
                hit.collider.GetComponentInParent<TargetHealth>();

            if (target != null)
            {
                target.TakeDamage(damage);
            }
        }

        Debug.Log("BOOM! Hand Cannon fired!");
    }
}
