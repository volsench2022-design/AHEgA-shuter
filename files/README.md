# Project Nexus — Unity Port

Starter scripts porting the browser prototype into a real Unity project, structured so multiplayer (Photon Fusion) can be layered on without a rewrite.

## Folder structure
```
Assets/Scripts/
  Player/    PlayerController.cs   - movement, look, crouch, sprint, jump
             PlayerHealth.cs       - IDamageable implementation
  Weapons/   WeaponData.cs         - ScriptableObject config (rifle/shotgun/sniper)
             WeaponController.cs   - firing, reload, ammo, hit detection
  AI/        BotAI.cs              - NavMesh patrol/engage/respawn
  Core/      IDamageable.cs        - shared damage interface
  Network/   (empty — added once Fusion is installed)
```

## Setup steps (in order)

1. **New Unity project** — 3D (URP recommended for the neon/glow look), Unity 2022 LTS or newer.
2. **Import scripts** — drop the `Scripts` folder into `Assets/`.
3. **Build the arena** — block out geometry (walls, cover, platforms) similar to the prototype. Mark floor + walls with a "Hittable" layer so raycasts hit them.
4. **Bake a NavMesh** over the floor (Window > AI > Navigation, or install the "AI Navigation" package for newer Unity versions) — required for `BotAI` to move.
5. **Player setup:**
   - Empty GameObject with `CharacterController` + `PlayerController.cs`
   - Child empty at eye height = camera pivot, with `Camera` underneath
   - Tag the player root `"Player"`
   - Add `PlayerHealth.cs` and `WeaponController.cs` to the player
6. **Weapon assets** — right-click in Project window > Create > NexusArena > Weapon Data, make three assets (Rifle/Shotgun/Sniper) matching the stats from the prototype (already used as defaults in `WeaponData.cs`), assign them to `WeaponController`'s loadout array.
7. **Bot setup:**
   - Capsule or simple humanoid model + `NavMeshAgent` + `BotAI.cs`
   - A child collider tagged `"Head"` for headshot detection
   - Tag bot bodies so `WeaponController`'s raycast can find `IDamageable` via `GetComponentInParent`
8. **Test single-player** — get movement, shooting, and bot AI feeling right before touching networking. This is the stage where most of the "game feel" work happens.

## Multiplayer (Photon Fusion) — now included

```
Assets/Scripts/Network/
  NetworkInputData.cs           - input struct sent to the simulating peer each tick
  NetworkPlayerController.cs    - networked movement/look (Fusion NetworkBehaviour)
  NetworkPlayerHealth.cs        - networked HP, RPC-based damage (server-authoritative)
  NetworkWeaponController.cs    - networked firing/reload/ammo, server-authoritative hit detection
  NetworkBotAI.cs               - bots simulated only on the host, synced via NetworkTransform
  GameLauncher.cs                - connects to Photon, hosts/joins rooms, spawns players
  LobbyUI.cs                     - simple host/join screen
Assets/Scripts/UI/
  HUDController.cs               - finds the local player once spawned, wires health/ammo/kills to UI
```

### Setup steps

1. **Install Fusion 2** via Unity Package Manager (add by git URL, or the `.unitypackage` from Photon's site). Sign up for a free App ID at the Photon dashboard, then paste it into **Fusion > Realtime Settings** in the Unity menu.
2. **Player prefab** — take your single-player Player GameObject and add: `NetworkObject`, `NetworkTransform`, then swap `PlayerController` → `NetworkPlayerController`, `PlayerHealth` → `NetworkPlayerHealth`, `WeaponController` → `NetworkWeaponController`. Drag this prefab into `GameLauncher`'s `playerPrefab` field.
3. **Bot prefab** — add `NetworkObject` + `NetworkTransform`, swap `BotAI` → `NetworkBotAI`. Bots should be placed in the scene or spawned by the host via `runner.Spawn(...)` at match start (a simple `BotSpawner` MonoBehaviour that calls `Spawn` for each of your existing spawn points is the natural next script if you want bots networked from the start rather than placed in-editor).
4. **Lobby scene** — a Canvas with a room-code input field + Host/Join buttons wired to `LobbyUI`, which is already wired to `GameLauncher`.
5. **HUD** — same Canvas layout as before (health bar, ammo text, kill feed), just point the fields at `HUDController` instead of the old single-player scripts. It auto-detects the local player once Fusion spawns it — no manual wiring needed per-match.
6. **Testing** — run one build + one Editor session (or two builds), Host from one, Join with the room code from the other. For faster iteration without building twice, look at **ParrelSync** (free asset) to run two Editor instances side by side.

### What's simplified in this scaffold (read before relying on it)

- **No lag compensation yet** — `NetworkWeaponController.FireRay()` raycasts against current positions. At real-world ping (50-150ms), this means shots can visually "miss" a target that already moved. Fusion has a built-in lag-compensation raycast (`Runner.LagCompensation`) that rewinds hitboxes to the shooter's timestamp — swap this in once basic hit registration is confirmed working end-to-end.
- **Damage amount isn't validated server-side** — `RPC_RequestDamage` trusts the `amount` the caller sends. Before anything public-facing, look up the attacker's actual equipped weapon on the host and compute damage there instead of trusting the value in the RPC.
- **`FindNearestPlayer()` in bot AI** grabs the first `Player`-tagged object in the scene — fine for solo vs. bots, but needs a real nearest-distance search once more than one human player is in a match.
- **`INetworkRunnerCallbacks` stub signatures** may need small adjustments depending on the exact Fusion package version you install (Photon tweaks these occasionally) — if it doesn't compile, let your IDE regenerate the interface stubs; the actual logic in `OnPlayerJoined`/`OnInput` won't need to change.

## What's not ported yet
- Menu/pause screens beyond the basic lobby
- Audio (the prototype synthesizes SFX at runtime; in Unity just use real `AudioClip` assets — much simpler)
- Viewmodel weapon meshes + recoil animation
- Kill feed messages aren't yet triggered automatically on kill — call `HUDController.AddKillFeedMessage()` from wherever you handle `RPC_NotifyDeath`/bot death events once those are wired to a shared game-state manager
