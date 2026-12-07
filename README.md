# Kismet Mock

*Visual*

<!-- Add your gameplay GIF or screenshot here, e.g.:
![Gameplay](Images/gameplay.gif)
-->

## Overview of the Game

The idea was to make a small first-person looter shooter inspired by Destiny's Strikes. The player explores a multi-room ProBuilder facility on foot, fighting through two side quadrants before facing a final Boss in the central area. Pulling the lever in each quadrant locks the doorway behind you and spawns three waves of NavMesh-driven enemies. Defeating enemies and clearing encounters drops randomized rarity weapons (Common to Legendary) that can be picked up, equipped, swapped, and managed in an inventory.

The main parts of the game are:

- **Player** – a first-person character moved with keyboard and mouse. It can walk, sprint, and jump, has 100 health with delayed regeneration (4 seconds after taking damage), and resets the scene 2 seconds after dying.
- **Weapons & Inventory** – ScriptableObject-based weapons (*Sting* HandCannon, *Streamer* Rifle, and *Scattershot* Shotgun) with ammo, reloading, spread, multi-pellet shotgun blasts, distance damage falloff, and pooled bullet trails. Each weapon drop is wrapped in an isolated `WeaponInstance` with rolled rarity stats so multiple copies don't overwrite each other.
- **Enemies & Boss** – capsule-based AI enemies driven by `NavMeshAgent` with patrol, chase, and ranged attack states, line-of-sight checks, floating damage numbers, and overhead health bars.
- **Strike Level** – a ProBuilder level organized into Quadrant A, Quadrant B, and a central Boss arena, using interactable levers, locking doorway barriers, and prerequisite-gated encounters.
- **HUD & Inventory Screen** – an `OnGUI` HUD showing crosshair, hitmarkers, player health bar, active weapon rarity/ammo/reload progress, loadout slots, `[E]` interaction prompts, Strike objective banner, and a toggleable inventory overlay (`I` / `Tab`).

Game features:

- Weapon inventory storing multiple distinct weapon instances (including duplicates of the same weapon asset)
- Equipping, unequipping, dropping into the world, and switching between equipped loadout slots (`1–3` or scroll wheel)
- Randomized weapon rarities (`Common` to `Legendary`) scaling damage, fire rate, and magazine size
- Distance-based damage falloff and multi-pellet shooting for shotguns
- Wave-based `StrikeEncounter` progression with prerequisite locking, doorway barriers, and guaranteed clear rewards
- Enemy AI with patrol, chase, aggro-on-hit, and ranged attack states using runtime-baked `NavMeshSurface`
- Delayed out-of-combat health regeneration and full scene reset on death

## Running It

- Download Unity **6000.5.3f1** (Unity 6) using the Unity Hub
- Clone or download the project
- Open the project folder (`Kismet Mock`) from the Unity Hub
- Open the scene `Assets/Scenes/SampleScene.unity` and press Play
- The game requires a computer with a mouse and keyboard

### Controls

| Action | Input |
|---|---|
| Move | WASD or Arrow keys |
| Look | Mouse |
| Sprint | Left Shift |
| Jump | Space |
| Shoot | Left mouse button |
| Reload | R |
| Switch Weapon | `1–3` keys or Mouse Scroll Wheel |
| Interact (Lever / Pick Up Loot) | E |
| Drop Active Weapon | G |
| Open / Close Inventory | I or Tab |

## Project Parts

### Scripts

- **GunScriptableObject** – ScriptableObject weapon asset handling spawning, despawning, ammo/reloading, multi-pellet raycasts, damage falloff, pooled `TrailRenderer` bullets, and `AudioSource` clip playback.
- **ShootConfig** / **TrailConfig** / **GunType** – ScriptableObject data configs for fire rate, damage, spread, pellets, falloff range, audio clips, and bullet trail visuals.
- **WeaponRarity** – Defines the 5 rarity tiers, display colors, and stat roll ranges.
- **WeaponInstance** – Wraps a `GunScriptableObject` template with a unique ID, rolled rarity stats, and an isolated runtime clone of the gun and its `ShootConfig`.
- **WeaponInventory** – Pure C# inventory and loadout manager storing `WeaponInstance` items, equipped slots, active slot switching, and inventory change events.
- **PlayerGunSelector** – Connects `WeaponInventory` to the player hierarchy (`GunParent`), handles camera-pitch/crosshair aiming, and supports picking up and dropping weapons.
- **PlayerAction** – Reads player input for shooting, reloading, weapon switching, dropping, and interacting with the nearest `IInteractable`.
- **PlayerHUD** – Renders the crosshair, hitmarkers, health bar, weapon/ammo readout, loadout bar, objective banner, interaction prompt, and inventory management window.
- **Health** / **IDamageable** / **PlayerHealthController** – Shared health and damage interface for the player and enemies, plus out-of-combat player regeneration and scene reset on death.
- **EnemyAI** – `NavMeshAgent` enemy AI with patrol, chase, aggro-on-hit, line-of-sight ranged attacks, damage flashes, and weapon loot drops.
- **StrikeEncounter** / **LeverInteractable** / **IInteractable** – Controls quadrant and boss wave progression, door barriers, `[E]` lever triggers, runtime `NavMeshSurface` baking, and clear rewards.
- **WeaponPickup** / **WeaponCatalog** / **DamageNumberPopup** – World loot pickups with rarity rings, runtime weapon catalog for drop pools, and floating damage popups.
- **WeaponInventoryTests** (editor only) – 15 EditMode NUnit tests covering inventory storage, equipping/switching, rolled stat isolation, damage falloff, health, and pickup/drop flow.

### Assets

- Weapon models: [Kenney Blaster Kit](https://kenney.nl/assets/blaster-kit)
- Player controller & environment props: Unity Starter Assets (First Person Controller)
- Muzzle flash & particle effects: Unity Particle Pack
- Level geometry: Unity ProBuilder (`com.unity.feature.worldbuilding`)
- Weapon audio: Custom `.wav` sound effects in `Assets/Sound/`

## Time Table

*(Adjust these estimates to match your actual hours before submitting)*

| Task | Time it Took (in hours) |
|---|---|
| Setting up Unity, GitHub, and Starter Assets | 2-3 |
| Base ScriptableObject shooting and trail pooling | 3-4 |
| Weapon inventory, instances, equip/unequip, and switching | 4-5 |
| Ammo, reloading, rarities, pickups, and damage falloff | 3-4 |
| Enemy AI, NavMesh, health system, and damage popups | 4 |
| Building the Strike level in ProBuilder | 5-6 |
| Strike encounters, levers, doors, and Boss flow | 3 |
| HUD, sounds, playtesting, and bugfixing | 3-4 |
| **All** | **27-33** |

## Known Issues

- The HUD and floating health bars/damage numbers use Unity IMGUI (`OnGUI`) rather than styled Canvas UI prefabs
- Enemies use Unity Capsule primitives by default unless a custom `EnemyPrefab` is assigned on `StrikeEncounter`
- Audio clips (`FireClip`, `ReloadClip`, `EmptyClip`) only play for weapons that have clips assigned in their `ShootConfig` asset (currently `RifleShootConfig` has `StreamerShot.wav` assigned)
- `StrikeEncounter.Doors` only close while an encounter is active unless exit/next-room doors are also hooked up via `OnEncounterCleared`

## References

- [Unity NavMesh and AI Navigation documentation](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html)
- [Unity Input System documentation](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.19/manual/index.html)
- [Unity ProBuilder documentation](https://docs.unity3d.com/Packages/com.unity.probuilder@latest)
- [Kenney Blaster Kit](https://kenney.nl/assets/blaster-kit)
