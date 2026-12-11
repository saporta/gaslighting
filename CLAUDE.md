# Gaslighting — project context

A short isometric **noir** game made in Unity. You play an electrician ("Scout") walking a dark brutalist city
at night, switching on lamps. The picture is black & white with film grain; colour seeps back in during
cutscenes and near propaganda posters ("Believe Him" / "Gaslighter").

- **Unity 6000.3.30f1 (6.3 LTS)**, **URP 17.3** (Forward+), **Input System 1.20** (`activeInputHandler: 1` =
  new system only; code still has `#if ENABLE_INPUT_SYSTEM` fallbacks), uGUI 2.0 (legacy `Text`, no TMP).
- Everything of ours lives in `Assets/Gaslighting/`. Namespace `Gaslighting` (editor tools: `Gaslighting.EditorTools`).
- Repo: `github.com/saporta/gaslighting`, branch `main`. Builds go to `build/win/` (git-ignored).

## Scenes (Build Settings order)

1. `Scenes/MainMenu.unity` — Figma-built menu: drag the key into the door to start → loads `CityLevels`.
2. `Scenes/CityLevels.unity` — **the game** (big file, ~115k lines of YAML).
3. `Scenes/IsometricTemplate.unity` — demo/template scene, not part of the play-through.

## Game flow (CityLevels)

Name-tag card drops in (game frozen, press X) → walk the street → pick up the key → locked door
`Door 1 (street)` → terrace → switch on lamps. Two lamps trigger cutscenes (`LampCutscene`):
- `garden_light` — courtyard ambience; a hand-drawn kid chases a butterfly and vanishes behind the lamppost
  (`CutsceneFlipbook`, atlas `Sprites/GardenKid`).
- `final_light` — searchlight on the road, war ambience, fleeing runners (`CutsceneRunners`) chased by a
  dissolving brutalist tank (`Prefabs/Tank`); ends by fading out and loading `MainMenu`.

`PosterSwitch` at the dead end of `Walk_Street_x` lights the huge `bigposter` (`PosterFloodlight`).
Camera zoom changes at `DoorPair_firstzoom`, `PosterSwitch` and `DoorPair_secondzoom` (see Camera below).
Esc opens the pause menu.

## Code map (`Assets/Gaslighting/Scripts`)

| Folder | What's there |
|---|---|
| `Camera/` | `IsometricCameraFollow` (rig on the camera's parent: ortho, fixed pitch/yaw, follows player; zoom levels FullyIn 5 / Mid 10.5 / FullyOut 16, `ZoomTo`, scroll zoom off). `CameraZoomChange` = serializable "change zoom when this happens" block used by doors, lamps, switches. |
| `Core/` | `GameInput` (static; `Blocked` freezes movement/interact while UI is open), `GameAudio` (clips from `Audio/Resources/GaslightingAudio`, `PlayAt`, music + hum layers that fade out during cutscenes, listener placed at the camera focus), `ScreenSaturation` (colour sources Cutscene/Posters, max wins → global `_GaslightingSaturationBoost`), `ScreenFade`, `GameHud`, `InteractionPrompt`, `LightFx`, `CircleLight`. |
| `Player/` | `IsometricPlayerController` (CharacterController, `Instance`, `Teleport`), `BillboardSprite` (camera-facing sprite, flips for left), `SpriteWalkCycle` (walk flipbook 8 fps speed-matched, breathing idle loop, footsteps on frames 0/4, flashlight anchor per frame), `CharacterLight`. |
| `World/` | `StreetLamp` (gas-lamp warm-up/flicker, buzz loop, fog clearing, optional zoom), `LampCutscene` (locks player, camera framing, ambience, saturation; `Started` event), `CutsceneRunners`, `CutsceneFlipbook`, `Poster` + `PosterSaturation`, `PosterFloodlight`, `LightSwitch`, `Lift`, `WalkableSurface` (invisible rectangles that define where you can walk), `LightShaft`, `LightGlow`, `BrutalistArchitecture` (procedural background city). `Doors/`: `DoorBase`/`Door`/`DoorPair` (teleport to linked door behind a fade; locks via `requiredKeyId`; door zoom is applied **instantly** during the black). |
| `Items/` | `KeyPickup`, `KeyInventory` (static). |
| `Fog/` | `FogOfDarkness` (layered ground fog + top-down clear mask), `FogRevealer`. |
| `UI/` | `HudUi` (shared overlay canvas 1920×1080 reference, Proto Mono font, line/box "trim path" drawing, easing, flicker, reveal helpers), `PromptUI` ("{E} LABEL"), `NotificationUI`, `NameTagScreen` + `Resources/NameTagSettings.asset`, `PauseMenu`, `MainMenu*`. |
| `Editor/` | Menu tools under **Tools > Gaslighting** (below), audio import rules, build script. |

Many runtime systems self-install via `[RuntimeInitializeOnLoadMethod]` (pause menu, name tag, HUD, audio
listener, saturation driver) — there is nothing in the scene for them.

## Look & rendering

- **Noir compositor**: `Shaders/NoirFilmCompositor.shader` + `Materials/NoirFilmCompositor.mat`, run by URP's
  Full Screen Pass Renderer Feature. B&W, contrast around a low pivot, local contrast, film grain (in display
  space, fades in light), flicker, vignette, **pixelation** (`_PixelSize`, 2 px at 1080p). Tweak on the material.
  URP's own Film Grain override is at 0 — grain comes from this shader.
- **Character sprites** use `Shaders/CharacterSprite.shader`; it must keep `SetUpSpriteInstanceProperties()`,
  `UnityFlipSprite()` and `unity_SpriteColor` (Core2D.hlsl) or SpriteRenderer flip/colour break.
- Scout art: `Sprites/Scout/` — 512×512 cells, PPU 240, pivot (0.5, 0.05), faces down-right (flipped for left).
  Walk & breathing idle are 4×2 sheets, 8 fps.
- Tank dissolve: URP Lit alpha-clip with a noise base map; `_Cutoff` per renderer via MaterialPropertyBlock.
- Posters: `Textures/Posters/*.png` (2160×3120), prefabs `Prefabs/Posters/Poster_*` (street, tilted, saturate
  nearby) and `PosterHuge_*` (on towers). Wall decal `WallSplatter`.

## UI style (match this for new UI)

Figma-derived: thin light-grey lines (`HudUi.LineColor` #D9D9D9) that **draw themselves in** (`HudUi.Box` +
`DrawPath`), dark translucent fills (`FillColor`), Proto Mono ~20 px uppercase text revealed from the left,
key boxes like `{E}` / `{X}` / `{ESC}` that flicker twice, Kyrilla Sans Serif Black for big numbers/titles.
Hover/selected = light fill + black text. All animation on unscaled time (the game is often paused).

## Audio

`Audio/Resources/GaslightingAudio/`: `Sfx_LightSwitch`, `Sfx_LightBuzz`, `Sfx_Footstep`, `Sfx_DoorOpen`,
`Sfx_KeyPickup`, `Amb_Courtyard`, `Amb_War`, `Mus_Background` (looping music), `Mus_HumLayer`.
`GaslightingAudioImport` sets import settings by prefix (`Amb_`/`Mus_` streamed Vorbis, short `Sfx_` mono ADPCM).
Components fall back to `GameAudio` clips when their own clip field is empty.

## Editor tools (Tools > Gaslighting)

Most scene tools say "(open scene)": they edit the open scene with Undo and mark it dirty — **save the scene
afterwards**. Re-running a tool rebuilds what it made. Useful ones:
- `Build Windows (build-win)` — removes missing scenes from Build Settings, builds to `build/win/gaslighting.exe`,
  writes `build/last-build.txt` with the result.
- `Set Up Zoom Sequence`, `Set Up Lamp Cutscenes`, `Add Fleeing Runners To final_light`, `Add Tank To final_light`,
  `Add Kid Animation To garden_light`, `Set Up bigposter Floodlight And Switch`, `Scatter Posters In City`,
  `Build Poster Prefabs`, `Build Wall Splatter Prefab`, `Build Tank Prefab`, `Generate Brutalist Architecture`,
  `Install Noir Film Compositor`, `Set Up Lift`.
- `Debug > Play garden_light / final_light Cutscene (Play mode)` — teleports to the lamp and plays it.

## Working on this project (notes for AI assistants)

- The user works with the Unity editor open. Script changes compile when Unity is focused / on Ctrl+R; check
  `%LOCALAPPDATA%\Unity\Editor\Editor.log` for `Tundra build success` or `error CS`.
- Prefer editor menu tools (C# in `Scripts/Editor`) for scene setup over hand-editing `CityLevels.unity`; small
  value edits in YAML are fine when the scene isn't dirty in the editor (Unity will offer to reload).
- Keep `.meta` files and GUIDs intact — a regenerated meta (new GUID) silently breaks references
  (this happened to `Sprites/NameTag/ElectricianPhoto.png`; `NameTagSettings.asset` points at its current GUID).
- Don't enter/leave Play mode or interrupt the user's own Play session without asking; keep Unity automation short.
- Commit/push only when asked.
