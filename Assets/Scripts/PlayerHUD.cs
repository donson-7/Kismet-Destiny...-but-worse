using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Compact gameplay HUD and toggleable Inventory screen (`I` / `Tab`).
/// </summary>
[DisallowMultipleComponent]
public class PlayerHUD : MonoBehaviour
{
    [SerializeField] private PlayerGunSelector GunSelector;
    [SerializeField] private PlayerAction PlayerAction;
    [SerializeField] private Key ToggleInventoryKey = Key.I;
    [SerializeField] private Key AlternateToggleKey = Key.Tab;

    private StarterAssetsInputs starterInputs;
    private Health playerHealth;
    private PlayerHealthController playerHealthController;
    private GunScriptableObject subscribedGun;
    private Texture2D pixelTex;
    private Vector2 scrollPos;

    private bool isInventoryOpen;
    private bool savedCursorLocked = true;
    private bool savedCursorInputForLook = true;
    private float hitmarkerTimer;
    private float damageFlashTimer;

    private void Awake()
    {
        if (GunSelector == null) TryGetComponent(out GunSelector);
        if (PlayerAction == null) TryGetComponent(out PlayerAction);
        TryGetComponent(out starterInputs);
        TryGetComponent(out playerHealth);
        TryGetComponent(out playerHealthController);

        pixelTex = new Texture2D(1, 1);
        pixelTex.SetPixel(0, 0, Color.white);
        pixelTex.Apply();
    }

    private void OnEnable()
    {
        if (playerHealth != null) playerHealth.OnDamaged += HandlePlayerDamaged;
    }

    private void OnDisable()
    {
        if (playerHealth != null) playerHealth.OnDamaged -= HandlePlayerDamaged;
        UnsubscribeGun();
        if (isInventoryOpen) SetInventoryOpen(false);
    }

    private void OnDestroy()
    {
        if (pixelTex != null) Destroy(pixelTex);
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            (Keyboard.current[ToggleInventoryKey].wasPressedThisFrame || Keyboard.current[AlternateToggleKey].wasPressedThisFrame))
        {
            SetInventoryOpen(!isInventoryOpen);
        }

        GunScriptableObject current = GunSelector != null ? GunSelector.ActiveGun : null;
        if (current != subscribedGun)
        {
            UnsubscribeGun();
            subscribedGun = current;
            if (subscribedGun != null) subscribedGun.OnTargetHit += HandleTargetHit;
        }

        if (hitmarkerTimer > 0f) hitmarkerTimer = Mathf.Max(0f, hitmarkerTimer - Time.deltaTime);
        if (damageFlashTimer > 0f) damageFlashTimer = Mathf.Max(0f, damageFlashTimer - Time.deltaTime);
    }

    private void OnGUI()
    {
        DrawDamageAndDeath();
        DrawObjectiveBanner();
        DrawPlayerHealthAndControls();
        DrawActiveWeapon();
        DrawLoadoutAndPrompt();

        if (isInventoryOpen) DrawInventoryWindow();
        else DrawCrosshair();
    }

    public void SetInventoryOpen(bool open)
    {
        if (isInventoryOpen == open) return;
        isInventoryOpen = open;
        if (PlayerAction != null) PlayerAction.IsCombatInputEnabled = !open;

        if (open)
        {
            if (starterInputs != null)
            {
                savedCursorLocked = starterInputs.cursorLocked;
                savedCursorInputForLook = starterInputs.cursorInputForLook;
                starterInputs.cursorLocked = false;
                starterInputs.cursorInputForLook = false;
                starterInputs.LookInput(Vector2.zero);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (starterInputs != null)
            {
                starterInputs.cursorLocked = savedCursorLocked;
                starterInputs.cursorInputForLook = savedCursorInputForLook;
            }
            Cursor.lockState = savedCursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !savedCursorLocked;
        }
    }

    private void HandleTargetHit(RaycastHit hit, float damage) => hitmarkerTimer = 0.14f;
    private void HandlePlayerDamaged(float amount, Vector3 hitPoint, Vector3 hitDir) => damageFlashTimer = 0.25f;

    private void UnsubscribeGun()
    {
        if (subscribedGun != null)
        {
            subscribedGun.OnTargetHit -= HandleTargetHit;
            subscribedGun = null;
        }
    }

    private void DrawCrosshair()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        DrawRect(new Rect(cx - 1f, cy - 13f, 2f, 8f), Color.white);
        DrawRect(new Rect(cx - 1f, cy + 5f, 2f, 8f), Color.white);
        DrawRect(new Rect(cx - 13f, cy - 1f, 8f, 2f), Color.white);
        DrawRect(new Rect(cx + 5f, cy - 1f, 8f, 2f), Color.white);
        DrawRect(new Rect(cx - 1f, cy - 1f, 2f, 2f), Color.white);

        if (hitmarkerTimer > 0f)
        {
            Color hm = new Color(1f, 0.3f, 0.2f, hitmarkerTimer / 0.14f);
            DrawRect(new Rect(cx - 8f, cy - 8f, 4f, 4f), hm);
            DrawRect(new Rect(cx + 4f, cy - 8f, 4f, 4f), hm);
            DrawRect(new Rect(cx - 8f, cy + 4f, 4f, 4f), hm);
            DrawRect(new Rect(cx + 4f, cy + 4f, 4f, 4f), hm);
        }
    }

    private void DrawDamageAndDeath()
    {
        if (damageFlashTimer > 0f)
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.85f, 0.08f, 0.08f, (damageFlashTimer / 0.25f) * 0.35f));
        }

        if (playerHealthController != null && playerHealthController.IsRespawning)
        {
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.15f, 0.02f, 0.02f, 0.65f));
            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0f, Screen.height * 0.4f, Screen.width, 80f),
                $"YOU DIED\nRespawning in {playerHealthController.RespawnCountdown:0.0}s...", style);
        }
    }

    private void DrawObjectiveBanner()
    {
        if (StrikeEncounter.ActiveEncounter == null && FindAnyObjectByType<StrikeEncounter>() == null) return;
        GUI.Box(new Rect(Screen.width * 0.5f - 260f, 14f, 520f, 30f), StrikeEncounter.CurrentObjectiveText);
    }

    private void DrawPlayerHealthAndControls()
    {
        if (playerHealth != null)
        {
            Rect bg = new Rect(20f, Screen.height - 96f, 240f, 26f);
            DrawRect(bg, new Color(0f, 0f, 0f, 0.7f));
            float pct = playerHealth.MaxHealth > 0f ? playerHealth.CurrentHealth / playerHealth.MaxHealth : 0f;
            DrawRect(new Rect(bg.x + 2f, bg.y + 2f, (bg.width - 4f) * Mathf.Clamp01(pct), bg.height - 4f), new Color(0.2f, 0.78f, 0.35f));
            GUI.Label(bg, $"  HP {Mathf.CeilToInt(playerHealth.CurrentHealth)} / {Mathf.CeilToInt(playerHealth.MaxHealth)}");
        }

        GUI.Box(new Rect(20f, Screen.height - 62f, 340f, 44f),
            "[LMB] Shoot | [R] Reload | [1-3/Scroll] Switch\n[E] Interact/Pickup | [G] Drop | [I/Tab] Inventory");
    }

    private void DrawActiveWeapon()
    {
        if (GunSelector == null) return;
        Rect area = new Rect(Screen.width - 280f, Screen.height - 108f, 260f, 90f);
        GUILayout.BeginArea(area, GUI.skin.box);

        WeaponInstance active = GunSelector.ActiveWeaponInstance;
        GunScriptableObject gun = GunSelector.ActiveGun;
        if (active != null && gun != null)
        {
            GUI.contentColor = WeaponRarityUtility.GetColor(active.Rarity);
            GUILayout.Label($"[{active.Rarity}] {active.Name} ({active.Type})");
            GUI.contentColor = Color.white;
            GUILayout.Label(gun.IsReloading
                ? $"Reloading... {Mathf.RoundToInt(gun.ReloadProgress * 100f)}%"
                : $"Ammo: {gun.CurrentAmmo} / {gun.MaxAmmo}   |   DMG {active.EffectiveDamage:0.#}");
        }
        else
        {
            GUILayout.Label("UNARMED");
        }

        GUILayout.EndArea();
    }

    private void DrawLoadoutAndPrompt()
    {
        if (GunSelector == null) return;
        WeaponInventory inv = GunSelector.Inventory;

        if (!isInventoryOpen && PlayerAction != null && PlayerAction.FocusedInteractable != null)
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 240f, Screen.height - 102f, 480f, 30f),
                $"[E] {PlayerAction.FocusedInteractable.GetPromptText()}");
        }

        float totalW = inv.EquippedSlotCount * 140f;
        GUILayout.BeginArea(new Rect(Screen.width * 0.5f - totalW * 0.5f, Screen.height - 60f, totalW, 42f));
        GUILayout.BeginHorizontal();
        for (int i = 0; i < inv.EquippedSlotCount; i++)
        {
            WeaponInstance w = inv.GetWeaponInSlot(i);
            bool active = i == inv.ActiveSlotIndex;
            GUI.contentColor = w != null ? WeaponRarityUtility.GetColor(w.Rarity) : Color.gray;
            string text = w != null ? $"[{i + 1}] {w.Name}" : $"[{i + 1}] Empty";
            GUILayout.Box(active ? $"> {text} <" : text, GUILayout.Width(136f), GUILayout.Height(34f));
        }
        GUI.contentColor = Color.white;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawInventoryWindow()
    {
        if (GunSelector == null) return;
        WeaponInventory inv = GunSelector.Inventory;

        Rect win = new Rect(Screen.width * 0.5f - 320f, Screen.height * 0.5f - 240f, 640f, 480f);
        GUILayout.BeginArea(win, "Weapon Inventory", GUI.skin.window);

        GUILayout.BeginHorizontal();
        GUILayout.Label($"Equipped ({inv.EquippedCount}/{inv.EquippedSlotCount}) | Stored ({inv.Weapons.Count})");
        if (GUILayout.Button("Close", GUILayout.Width(70f))) SetInventoryOpen(false);
        GUILayout.EndHorizontal();

        for (int i = 0; i < inv.EquippedSlotCount; i++)
        {
            WeaponInstance sw = inv.GetWeaponInSlot(i);
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label(sw != null ? $"Slot {i + 1}: [{sw.Rarity}] {sw.Name} (DMG {sw.EffectiveDamage:0.#})" : $"Slot {i + 1}: <Empty>");
            if (sw != null && i != inv.ActiveSlotIndex && GUILayout.Button("Select", GUILayout.Width(60f))) GunSelector.SwitchToSlot(i);
            if (sw != null && GUILayout.Button("Unequip", GUILayout.Width(70f))) GunSelector.UnequipSlot(i);
            GUILayout.EndHorizontal();
        }

        scrollPos = GUILayout.BeginScrollView(scrollPos, GUI.skin.box, GUILayout.ExpandHeight(true));
        for (int i = 0; i < inv.Weapons.Count; i++)
        {
            WeaponInstance w = inv.Weapons[i];
            int slot = inv.GetSlotIndex(w);
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUI.contentColor = WeaponRarityUtility.GetColor(w.Rarity);
            GUILayout.Label($"[{w.Rarity}] {w.Name} | DMG {w.EffectiveDamage:0.#} | MAG {w.EffectiveMagazineSize}");
            GUI.contentColor = Color.white;

            if (slot < 0 && GUILayout.Button("Equip", GUILayout.Width(55f))) GunSelector.EquipWeapon(w);
            else if (slot >= 0 && GUILayout.Button("Unequip", GUILayout.Width(65f))) GunSelector.UnequipWeapon(w);

            for (int s = 0; s < inv.EquippedSlotCount; s++)
            {
                if (s != slot && GUILayout.Button($"S{s + 1}", GUILayout.Width(30f))) GunSelector.EquipWeapon(w, s);
            }

            if (GUILayout.Button("Drop", GUILayout.Width(50f)))
            {
                GunSelector.DropWeapon(w);
                GUILayout.EndHorizontal();
                break;
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();

        DrawRollFooter();
        GUILayout.EndArea();
    }

    private void DrawRollFooter()
    {
        WeaponCatalog catalog = Resources.Load<WeaponCatalog>("WeaponCatalog");
        IReadOnlyList<GunScriptableObject> list = catalog != null && catalog.Weapons.Count > 0 ? catalog.Weapons : GunSelector.StartingGuns;
        if (list == null || list.Count == 0) return;

        GUILayout.BeginHorizontal();
        GUILayout.Label("Roll Loot:", GUILayout.Width(70f));
        HashSet<GunScriptableObject> seen = new HashSet<GunScriptableObject>();
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && seen.Add(list[i]) && GUILayout.Button($"+ {list[i].Name}"))
            {
                GunSelector.PickupWeapon(WeaponInstance.RollLoot(list[i]));
            }
        }
        GUILayout.EndHorizontal();
    }

    private void DrawRect(Rect rect, Color color)
    {
        if (pixelTex == null) return;
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, pixelTex);
        GUI.color = prev;
    }
}
