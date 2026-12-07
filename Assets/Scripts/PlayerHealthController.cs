using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
public class PlayerHealthController : MonoBehaviour
{
    [SerializeField, Min(0.2f)] private float ResetDelay = 2.0f;
    [SerializeField, Min(0f)] private float RegenDelay = 4.0f;
    [SerializeField, Min(0f)] private float RegenRate = 10f;

    private Health health;
    private FirstPersonController firstPersonController;
    private PlayerAction playerAction;
    private Coroutine resetCoroutine;
    private float lastDamagedTime = float.NegativeInfinity;

    public float RespawnCountdown { get; private set; }
    public bool IsRespawning => health != null && health.IsDead;

    private void Awake()
    {
        health = GetComponent<Health>();
        TryGetComponent(out firstPersonController);
        TryGetComponent(out playerAction);
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDamaged += HandlePlayerDamaged;
            health.OnDied += HandlePlayerDied;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDamaged -= HandlePlayerDamaged;
            health.OnDied -= HandlePlayerDied;
        }
    }

    private void Update()
    {
        if (health == null || health.IsDead || RegenRate <= 0f) return;
        if (Time.time >= lastDamagedTime + RegenDelay && health.CurrentHealth < health.MaxHealth)
        {
            health.Heal(RegenRate * Time.deltaTime);
        }
    }

    private void HandlePlayerDamaged(float _, Vector3 __, Vector3 ___) => lastDamagedTime = Time.time;

    private void HandlePlayerDied()
    {
        if (resetCoroutine == null) resetCoroutine = StartCoroutine(ResetSceneRoutine());
    }

    private IEnumerator ResetSceneRoutine()
    {
        if (playerAction != null) playerAction.IsCombatInputEnabled = false;
        if (firstPersonController != null) firstPersonController.enabled = false;

        RespawnCountdown = ResetDelay;
        while (RespawnCountdown > 0f)
        {
            RespawnCountdown = Mathf.Max(0f, RespawnCountdown - Time.deltaTime);
            yield return null;
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
