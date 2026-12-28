---
name: geogame-core
description: >-
  Enforces GeoSpacialGame / GeoGame architecture: pure C# core, mock GPS in
  Editor, real GPS on device, encounter FSM, primitives-only content, and
  IP-agnostic systems. Use when adding GPS, encounters, inventory, movement UI,
  spawns, or any gameplay in this Unity project.
---

# GeoGame core

## Assemblies

| Assembly | Path | Rule |
| :--- | :--- | :--- |
| `GeoGame.Core` | `Assets/Scripts/Core/` | `noEngineReferences: true`. No `UnityEngine`. |
| Default (Bootstrap/Services) | `Assets/Scripts/Bootstrap/`, `Assets/Scripts/Services/` | MonoBehaviours OK. |
| `GeoGame.Core.Tests` | `Assets/Tests/EditMode/` | Editor-only, references Core + nunit. |

Do not put Haversine, FSM, inventory, or jitter filtering in MonoBehaviours. Put them in Core and call them from the controller.

## Location

- WGS84: `GeoCoordinate(Latitude, Longitude, TimestampUtc)`.
- Earth radius: `GeoMath.EarthRadiusMeters = 6371000.0`.
- Encounter radius: 30 m unless a task says otherwise.
- Editor: `MockLocationProvider` + waypoints. Device: `UnityGpsLocationService`.
- First device fix becomes origin. Place the test spawn ~25 m from that fix — never the San Francisco editor coordinate on a phone.
- Filter GPS with `GpsJitterFilter` (accuracy cap + max speed). Reject teleports; do not trust client GPS once a backend exists.

## Encounter FSM

`Overworld → EncounterStarting → InEncounter → Resolving → Cooldown → Overworld`

Invalid transitions return `false`. After resolve, require leaving the radius before the same spawn can start again (`_awaitingExitFromSpawn`).

## Content constraints

- Code-first. Primitives and uGUI `Text`/`Button` only until a task asks for map/AR/art.
- Care Bears / Care-a-Lot is an **internal design sandbox**. Keep IDs, class names, and UI copy IP-agnostic (`mock_spawn_001`, franchise colors as data, not trademarks).
- Map: OSM/Esri **raster tiles** via `WebMercator` + `OsmTileMap` (no Mapbox/Google SDK). Tile math stays in Core. Editor mock still uses SF waypoints; device origin is still the first GPS fix. To check a lat/lon against zoom-17 tiles, run `geo_tile.py` from the personal `windows-host-tools` skill (do not copy it into this repo).
- No AR loop, no backend until the local walking loop is stable.

## Verify before calling a phase done

1. EditMode tests in `GeoGame.Core.Tests` (write `Temp/geo-test-results.txt`).
2. Play Mode: mock walk → encounter → Capture/Flee → inventory HUD (Editor must be focused).
3. Device: GPS overlay, movement trail/minimap, spawn near the player.

Bootstrap lives on `GeolocationGame` in `Assets/Scenes/SampleScene.unity`.
