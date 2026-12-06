using System.Collections;
using StarterAssets;
using UnityEngine;

/// <summary>
/// Manages player health, respawn countdown, and safeCharacterController teleportation on death.
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerHealthController : MonoBehaviour
{
    [SerializeField, Min(0.5f)]
    private float RespawnDelay = 2.5f;

    private Health health;
    private CharacterController characterController;
    private FirstPersonController firstPersonController;
    private PlayerAction playerAction;

    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private Coroutine respawnCoroutine;

    public Health Health => health;
    public float RespawnCountdown { get; private set; }
    public bool IsRespawning => health != null && health.IsDead;

    private void Awake()
    {
        health = GetComponent<Health>();
        TryGetComponent(out characterController);
        TryGetComponent(out firstPersonController);
        TryGetComponent(out playerAction);
    }

    private void Start()
    {
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDied += HandlePlayerDied;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDied -= HandlePlayerDied;
        }
    }

    private void HandlePlayerDied()
    {
        if (respawnCoroutine != null)
        {
            StopCoroutine(respawnCoroutine);
        }

        respawnCoroutine = StartCoroutine(RespawnRoutine());
    }

    private IEnumerator RespawnRoutine()
    {
        if (playerAction != null)
        {
            playerAction.IsCombatInputEnabled = false;
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = false;
        }

        RespawnCountdown = RespawnDelay;
        while (RespawnCountdown > 0f)
        {
            RespawnCountdown = Mathf.Max(0f, RespawnCountdown - Time.deltaTime);
            yield return null;
        }

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        transform.SetPositionAndRotation(spawnPosition, spawnRotation);

        if (characterController != null)
        {
            characterController.enabled = true;
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = true;
        }

        if (playerAction != null)
        {
            playerAction.IsCombatInputEnabled = true;
        }

        health.ResetHealth();
        respawnCoroutine = null;
    }
}
