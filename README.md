# SpiritCallerNoCollision
Author: **saltyH** · Version: **1.0.0** · Valheim Deep North / Spirit Caller

<img width="740" alt="image" src="https://github.com/user-attachments/assets/70a6f3b3-3041-4a9d-822b-e8e4e69b5bd0" />

Lightweight **client-side** BepInEx plugin. Disables physical body collisions **only** between players and the four Spirit Caller creatures:
`Bjorn_spiritcaller`, `Moose_spiritcaller`, `Wolf_spiritcaller`, `Boar_spiritcaller`.

It does **not** change collision layers, combat damage, terrain collision, enemy collision or normal tamed animals. Trigger colliders are intentionally preserved. There are no Harmony patches, Jötunn dependency, or server RPCs.

## Build in Visual Studio 2022

1. Install the .NET SDK that supports `netstandard2.1` and BepInExPack for Valheim.
2. Set environment variable `VALHEIM_DIR` to the Valheim install directory (the folder containing `valheim.exe`). Restart Visual Studio after setting the variable. Or run `dotnet build -c Release -p:ValheimDir="C:\\...\\Valheim"`.
3. Open `SpiritCallerNoCollision.csproj` and build **Release**.
4. Copy `bin/Release/netstandard2.1/SpiritCallerNoCollision.dll` to `Valheim/BepInEx/plugins`.
5. Launch Valheim. Settings appear in BepInEx Configuration Manager if installed (or edit `BepInEx/config/saltyh.spiritcallernocollision.cfg`).

## Config

- `General.Enabled` (default `true`): Enable/disable collision ignoring. Turning it off restores ignored pairs.
- `General.ScanIntervalSeconds` (default `1`): Detection interval; minimum `0.2` seconds.

## Implementation details

Every interval, scan active players and characters, identify spirit prefabs by exact Unity object name, and use `Physics.IgnoreCollision(playerCollider, spiritCollider, true)` only for non-trigger colliders. Maintain a cache of pairs, restore pairs when disabled, and remove stale pairs on despawn. Newly spawned summons can have up to one scan interval of normal collision.

`Physics.IgnoreCollision` is a **local physics setting**. Each client who wants to walk through the summons should install the plugin; the server need not install it. Collision simulation by other unmodded peers can produce minor corrections.

## Test checklist (game validation required)

- Spawn all four spirit types; walk through each.
- Walk through a spirit summoned by another player.
- Check terrain, walls, buildings, enemies and attacks remain unaffected.
- Toggle `Enabled` off and on; verify body blocking returns then disappears.
- Test world reload, teleportation, summon despawn and multiplayer.

## Verification status

Source created and checked structurally. **Not compiled against the user's installed Valheim assemblies, and not tested in the game.** API changes across game versions may require adjusting references or source code.
