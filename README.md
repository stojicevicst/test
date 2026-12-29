# GeoSpacialGame

Unity 6 URP geolocation walking game. Folder on disk is still `test`; the player product name is **GeoSpacialGame** (`com.geospacial.game`).

Editor play uses a mock GPS walk through San Francisco. A phone APK uses real GPS. The overworld is a north-up OpenStreetMap raster (Esri streets as fallback), with a primitive player marker, spawn, trail, and uGUI HUD. Capture/Flee still runs on a 30 m encounter radius.

## How location works

| Environment | Provider | Origin | Map |
| :--- | :--- | :--- | :--- |
| Unity Editor | `MockLocationProvider` waypoints | Fixed SF coordinate | OSM tiles around that origin |
| Android device | `UnityGpsLocationService` + `GpsJitterFilter` | **First GPS fix** | OSM tiles around that fix |

Do not place the editor San Francisco spawn on a phone. Device spawn is offset ~8 m east / 24 m north from the first fix.

Permissions: fine + coarse location, internet, network state. Android entry is `UnityPlayerActivity` with `MAIN`/`LAUNCHER` (not GameActivity). Scripting backend is IL2CPP ARM64, min API 26. Input System is **Both** so `Input.location` works.

## Versions

`PlayerSettings.bundleVersion` is the user-facing version. `AndroidBundleVersionCode` must go up for each store/sideload install that should replace the previous APK.

| Version | Code | What it is | Sideload APK |
| :--- | :--- | :--- | :--- |
| **0.1** | — | Empty Unity 6 URP project (`df679c0`). | none |
| **0.2** | — | First GeoSpacialGame snapshot: Core (Haversine, encounter FSM, inventory, mock GPS), primitives world, EditMode tests. No device GPS, no APK. Git `e70963f`. | none |
| **0.3.0** | 3 | Phase 3 phone loop: real GPS, jitter filter, movement trail, minimap, GPS HUD, nearby spawn. Built, but Unity **GameActivity** produced an APK with **no launchable activity**, so the icon did not appear on the phone. | `APKs/GeoSpacialGame-0.3.0-2026-12-28.apk` |
| **0.3.1** | 3 | Same gameplay as 0.3.0. Custom `AndroidManifest.xml` forces `UnityPlayerActivity` + `MAIN`/`LAUNCHER`. This is the first APK that shows up and runs on a phone (green plane, no street map). | `APKs/GeoSpacialGame-0.3.1-2026-12-28.apk` |
| **0.4.0** | 4 | Street map: `WebMercator` + `OsmTileMap` (OSM, Esri fallback, disk cache), north-up orthographic camera, `INTERNET` permission. Editor Play Mode showed streets; **phone showed gray placeholders** (tiles downloaded, URP Unlit not in the player). | `APKs/GeoSpacialGame-0.4.0-2026-12-28.apk` |
| **0.4.1** | 5 | Map render fix: baked `Resources/MapTileUnlit` URP material so the shader ships in the APK, RGBA32 textures, `_BaseMap`/`_MainTex` + MaterialPropertyBlock. Phone confirmed streets. | `APKs/GeoSpacialGame-0.4.1-2026-12-28.apk` |
| **0.4.2** | 6 | HUD debug text: yellow with black outline so GPS overlay stays readable on light map tiles. | `APKs/GeoSpacialGame-0.4.2-2026-12-28.apk` |
| **0.4.3** | 7 | TASK-002 phone reliability: Resources trail/marker materials, GPS retry, coarse location, origin relock, map tile retry, OSM/Esri attribution. | `APKs/GeoSpacialGame-0.4.3-2026-12-29.apk` |

APKs live on Drive: `Geolocation Game Development/APKs/`. They are gitignored.

### What 0.4.0 has that 0.3.1 does not

- Raster street tiles under the player instead of a green ground plane
- Tile math in `GeoGame.Core` (`MapTileId`, `WebMercator`)
- `OsmTileMap` download/cache in `Assets/Scripts/Services/`
- Internet + network-state permissions

### What every 0.3+ build already has

- Mock GPS in Editor, real GPS on device
- Encounter FSM: Overworld → EncounterStarting → InEncounter → Resolving → Cooldown
- Capture / Flee, inventory HUD, trail, minimap
- GPS accuracy/speed overlay and “keep the phone outdoors” wait screen

## Layout

```
Assets/Scripts/Core/        GeoGame.Core (no UnityEngine)
Assets/Scripts/Services/    GPS + OSM tile MonoBehaviours
Assets/Scripts/Bootstrap/   GeolocationGameController
Assets/Tests/EditMode/      NUnit tests (24 passing as of 0.4.3)
Assets/Plugins/Android/     Location + internet + launcher activity
Assets/Scenes/SampleScene   Bootstrap object: GeolocationGame
```

## Run

1. Open the project in **Unity 6000.7.1f1**.
2. Open `Assets/Scenes/SampleScene`.
3. Press Play (keep the Editor focused — ticks pause when unfocused).
4. Mock walk hits the yellow spawn; Capture/Flee; tiles load if the machine has internet.

EditMode tests write `Temp/geo-test-results.txt` (`passed=N;failed=N;...`).

Phone: sideload `GeoSpacialGame-0.4.3-2026-12-29.apk` from Drive. Grant location **and** keep internet on so map tiles can download. Stay outdoors for a first fix. If GPS wait stalls, tap **Retry GPS**. 0.4.0 downloads tiles but draws gray; 0.3.1 has no map.
