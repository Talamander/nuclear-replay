# Nuclear Replay for agents and scripts

Nuclear Replay records the Nuclear Option matches you host and renders any moment as an MP4 clip.
It is free. Players use the mod alone: the in-game viewer watches replays and records clips. The
command line tool `nr` drives the same mod from scripts and agents: it lists recordings and moments,
installs the mod, opens a replay in the game and renders clips headless. `nr` is not in the release;
build it from source (`docs/DEVELOPMENT.md`).

Developers: see `app/AGENTS.md` for the code layout and rules. The contract with the in-game plugin
(demo files, job files, shot lists, progress) is `docs/PRODUCT-CONTRACT.md`.

## Quick start

```
nr status --json                          # game found? mod installed? ffmpeg present? fixes for each problem
nr list --json                            # recordings, newest first
nr events latest --moments --json         # launches and kills, each with an index
nr render latest --event 12 --style victim_cut --size vertical --json
```

`render` writes a job file, starts the game through Steam (`-applaunch 2168680 -ncRenderJob <job>`),
and follows `progress.json` until the plugin reports `done` or `error`. The game opens by itself,
films the clip and closes. Do not render while someone is playing: the game takes the screen and GPU,
and render refuses to start while Nuclear Option is running.

## Building a clip command

`nr render` takes the moment, camera style, format, frame rate, HUD, encoder, quality and file name
as options. Options left at their defaults can be left out. `nr shots make` writes the camera list
for a clip to a JSON file and prints the matching `nr render ... --range A:B --shots FILE` line. Edit
the cameras by hand or with an agent, then run it.

## JSON output

Every command takes `--json` and prints one result document on stdout:

```json
{ "ok": true,  "command": "list", "data": { ... } }
{ "ok": false, "command": "render", "error": { "code": "game_running", "message": "...", "fix": "..." } }
```

`error.fix` is a plain-English next step. Show it to the user or act on it.

Long commands (`render` without `--no-wait`) first print NDJSON progress lines, one compact object
per line, each with `"type":"progress"`. The result document comes last and is indented. To parse:
drop lines whose JSON has `type == "progress"`, then parse the rest as one document.

Exit codes: `0` success, `1` the operation failed (game missing, launch failed, render failed),
`2` the input was invalid (bad shot list, unknown recording, bad range or size).

The JSON is stable: fields get added, never renamed or removed.

## Commands

```
nr status                         game, BepInEx, plugins, Proton override, ffmpeg, recordings
nr install [--from DIR] [--bepinex ZIP] [--no-proton-fix] [--no-ffmpeg] [--steps]
                                  install or update BepInEx 5 and the mod; close the game first.
                                  Then downloads ffmpeg when there is none (--no-ffmpeg skips it).
                                  Also gives the in-game viewer the ffmpeg and clips folder (see
                                  "The in-game replay viewer"). data.summary lists what was done in
                                  plain sentences; --steps also prints every file written or kept.
                                  data.ffmpeg.action is installed, kept, missing, skipped or failed;
                                  a failed download does not fail the install (data.ffmpeg.error)
nr ffmpeg status                  which ffmpeg is used (path, source: setting|shared|bundled) and
                                  whether the pinned build is in <game>/NuclearReplay/tools/ffmpeg
nr ffmpeg install [--force]       download the pinned ffmpeg build there (see "Video encoder")
nr list [--dir DIR]               recordings, newest first: map, date, length, players,
                                  launches, kills, missile_hits
nr events <demo> [--moments]      header plus timeline; --moments keeps only launches and kills
nr presets                        camera styles, sizes, shot cameras and targets
nr shots schema                   JSON Schema for shot lists
nr shots validate <file> [--demo <demo>]     exit 2 when the list has errors
nr shots make <demo> (--event N | --at SECONDS | --range A:B) [--style S] [--pre 5] [--post 6] [--out FILE]
nr render <demo> (--event N | --at SECONDS | --range A:B[,C:D]) [--pre 5] [--post 6]
          [--shots FILE | --style S] [--size 1080p|vertical|4k|WxH] [--fps 60]
          [--out DIR] [--hud] [--encoder auto|nvenc|vulkan|x264] [--quality 19] [--name PREFIX]
          [--dry-run] [--no-wait]
nr open <demo> [--at SECONDS] [--focus SECONDS] [--dry-run]
                                  opens the recording in the in-game replay viewer (visible game
                                  window); clips recorded there go to the clips folder
nr watch <demo> [--at SECONDS | --event N [--pre 5]] [--shots FILE] [--dry-run]
                                  plays the replay in the game with a fixed shot list (no viewer)
nr preview <demo> (--event N | --at SECONDS | --range A:B) [--pre 5] [--post 6]
          [--style S | --shots FILE] [--size 854x480] [--fps 20] [--quality 70] [--hud]
          [--out DIR] [--latest-only] [--mjpeg PORT] [--max-frames N] [--seek-frames]
          [--commands [--paused]] [--show-window] [--simulate [--simulate-speed 10]] [--dry-run]
                                  plays part of a recording in the game in the background and saves
                                  small JPEG frames (for scripts). See
                                  "Preview frames" below
nr thumbs <demo> [--event N ...] [--no-match] [--all] [--list] [--size 320x180]
          [--show-window] [--dry-run] [--no-wait] [--simulate [--simulate-speed 10]]
                                  still pictures of moments and the match card, cached per recording
nr diagnostics [--out FILE]       one text file for bug reports: status, settings, nr log,
                                  the end of BepInEx/LogOutput.log, the last render job
nr settings                       show settings
nr settings set <key> <value>     game_dir, output_dir, demo_dir, ffmpeg_path, default_fps, ...
```

Global options: `--json` and `--game-dir DIR` (for this command only, not saved).

`<demo>` is a path, a file name from `nr list` (with or without `.ncdemo`), part of a name, or `latest`.

## Picking the moment

- `--event N`: the index from `nr events --moments` (a launch or a kill). The clip runs from
  `--pre` seconds before it to `--post` seconds after it (defaults 5 and 6).
- `--at SECONDS`: the same, around a replay second. Use it for recordings without events.
- `--range A:B[,C:D]`: replay seconds, one clip per range. Ranges must not overlap (touching ranges
  such as `10:20,20:30` are fine). Ranges past the end of the recording are an input error (exit 2).

Replay seconds count from the first record in the demo. `nr events --json` gives each moment its
`index`, `t`, `camera_target` (`unit:<id>`) and, for launches, `missile_target`. A kill's `t` is the moment
the killer's weapon hit the victim when the recording has it (recorder 0.5.1 and later); those kills also carry
`kill_feed_t`, the game's kill feed message, which comes when the victim dies, often 2 to 3 s later. Kills in
older recordings, and kills with no weapon hit on record, have only the kill feed time in `t`.

A kill "pairs" with a missile launch when the same aircraft fired at that target with a guided
missile up to 90 s before. `missile_hits` in `nr list` counts paired kills. The missile camera styles
use the pair: on a paired kill they start on the shooter, ride the missile and end on the target.

## Camera styles

| Style | What it does |
| --- | --- |
| `cinematic_chase` | A smooth low-side chase on the shooter (`chase_cine`), then rides the missile to the hit. Default. |
| `victim_cut` | Rides the missile, then cuts to the target going down at impact. |
| `missile_follow` | Stays on the missile from launch to impact, then holds on the hit. |
| `chase` | Behind the aircraft, steady. |
| `orbit` | Circles the aircraft (the victim on a kill). |
| `flyby` | A spotter camera watching the action pass by. |
| `cockpit` | From the pilot's seat. |
| `action` | Behind the aircraft on a springy arm: swings out in turns, drops back under thrust, leads into the turn. |
| `two_shot` | Frames the shooter and its target together (the killer and the victim on a kill), with the `two_shot` camera. |

`nr presets --json` lists them with the sizes, shot cameras and targets.

## Shot lists

```json
{ "shots": [
  { "t": 11.44,  "camera": "chase", "target": "unit:128", "fov": 50 },
  { "t": 16.844, "camera": "chase", "target": "unit:139", "fov": 60, "hold": 3 }
] }
```

- `t`: replay seconds. Required. Each shot runs until the next one.
- `camera`: `orbit`, `chase`, `cockpit`, `tv`, `free`, `relative`, or the cinematic `chase_cine`, `action`, `ride`
  and `two_shot` (options below). Default `orbit`. `cockpit` needs an aircraft; every other camera works on any unit.
- `target`: `host`, `auto`, `latest_missile`, `latest_host_missile`, `unit:<id>`, `name:<text>`, `type:<text>`.
  Default `host`. `unit:` and `name:` work for every kind of unit: aircraft, helicopters, ships, ground vehicles,
  missiles and buildings. `name:` matches part of the unit's name, else part of a player's name (player names come from the recording's event annotations, so they work in replays). `type:` picks a
  live unit whose type or type code contains the text (`type:frigate`, `type:Spearhead`), or whose kind is the text
  (`aircraft`, `helicopter`, `ship`, `ground`, `missile`, `building`); with several matches it takes the one nearest
  the last view. Unit ids, names and types are in `nr events --json` and in the viewer's unit list (B).
- `fov` in degrees and `hold` in seconds are optional. `hold` is how long the camera stays on a destroyed target before it cuts to the nearest live aircraft (default 3); a detonated missile holds a still view of the explosion.
- `then`: optional shot object (`camera`, `target`, `fov`, `hold`) to cut to once the target is gone and the hold is over, instead of the nearest aircraft. `victim_cut` uses `"hold": 0` with `"then"` on the victim, so the cut follows the missile even when the recording has only the kill feed time, which can be seconds after the hit.
- `follow_missiles`: optional `true` to cut to each missile the target launches, with the shot's own camera, and back to the target once the missile is gone and the hold is over. It takes only that unit's missiles; `auto` cuts to every launch on the map. `false` on an `auto` target stops its missile cuts. The in-game viewer's camera keys 1, 4, 5 and 8 use it at a hand-picked time (Shift+3 turns it off), keys 2 and 3 always do.

Lighting (optional; docs/LIGHTING.md has the details). Lists without these keys render as before:

- `time_of_day` (hours 0-24; 6.5 dawn, 17.3 golden hour, 17.8 dusk), `sun_azimuth` (compass degrees, or `"camera"`
  to put the sun `sun_camera_off` degrees, default 15, right of the view), `fog` (haze multiplier, 0.25 clear air to
  4 thick), `weather` (0 clear to 1 storm), `cloud_height` (meters). On a shot, or in a root `"lighting"` object as
  the default for every shot; a shot's key wins.
- `backlight: true` on `chase_cine`, `flyby`, `track_from` or `keyframe` puts the camera on the far side of the
  subject from the sun. Tune with `backlight_off` (0-90 degrees, default 15), `backlight_side` (`left`/`right`),
  `backlight_pitch` (-89 to 89), `backlight_at` (track_from seconds ahead), `backlight_height` (chase_cine meters
  up), `backlight_min` / `backlight_max` (ground search, meters).
- The sun's path is fixed per map; a time sets its elevation. A backlit look wants a low sun: 17.3-17.8 h or 6.5 h.
  After about 17.9 h the sun light is off.
- `nr shots validate` errors on out-of-range values and warns on `backlight` for other cameras, `backlight_*`
  without `backlight`, `fog` above 10, `cloud_height` above 12000 and unknown keys in the root `lighting`.

```json
{ "lighting": { "time_of_day": 17.3 },
  "shots": [ { "t": 15, "camera": "chase_cine", "target": "unit:11706", "fov": 45, "backlight": true } ] }
```

Lens fields (optional, per shot; a `then` shot uses its own, not its parent's; a shot without any of them renders exactly as before):

- `focal_mm`: focal length in mm (8 to 600). Wins over `fov` when both are set (the validator warns).
- `sensor`: `super35` (default, 24.89 x 18.66 mm) or `full_frame` (36 x 24 mm). The frame is the
  widest crop of the sensor at the output aspect, so 35 mm on Super 35 at 16:9 is 22.6 degrees vertical,
  100 mm is 8.0 and 200 mm is 4.0.
- `dof`: `true` (f/2.8, focus on the target) or `{ "f_stop": 2.8, "focus": "target" | <metres>, "enabled": true }`.
  "target" is the distance along the view to the shot's target. Depth of field uses URP's Bokeh mode,
  matched to the real lens: a point at infinity blurs by the same share of the frame as through the
  real lens on the chosen sensor, up to URP's cap of 14 pixels radius. Aircraft a few hundred metres
  away are only a little soft at f/2.8; use 135 to 300 mm, f/1.4 to f/2 and a close target for a soft
  background.
- `vignette`, `grain`, `chromatic`, `motion_blur`: amounts from 0 (off, the default) to 1; `true` is
  0.5. Motion blur is URP's camera-only blur (URP 14 has no per-object blur), so on a camera that
  moves with an aircraft the aircraft blurs as much as the ground; it suits fixed and slow cameras,
  or low amounts.
- The effects run through a URP Volume at priority 1000 on a spare layer. The game's own
  post-processing (bloom, tonemapping, color, its vignette) runs on an Overlay camera
  `postProcessingRenderer` under `Main Camera`, so the lens layer is added to that camera's volume
  mask, and only the parameters an effect sets are overridden. The game's look stays; an effect that
  is off leaves the game's vignette alone. While depth of field or motion blur is on, that camera's
  clip planes and field of view follow `Main Camera`, and it stops clearing the depth buffer (URP
  clears it for Overlay cameras by default, and depth of field then read every pixel as the far
  plane, so the subject blurred like the background). All of it is put back when the effect or the
  replay ends.
- Autofocus is measured again as `Main Camera` starts drawing, so a fast target is not a frame
  behind. The log has `Lens focus <unit>: ... m at render (LateUpdate had ...), straight line ...,
  bounds centre along view ...` for the first frames on each target.
- Path keys (`camera: "path"`) also take `focal_mm`, `focus` (metres or "target") and `f_stop`. With
  `dof` on the shot, focus moves from key to key in dioptres at the camera's progress (a focus pull);
  keys without them use the shot's.

```json
{ "t": 175, "camera": "chase_cine", "target": "unit:12066", "focal_mm": 200, "distance": 160,
  "dof": { "f_stop": 1.4, "focus": "target" }, "grain": 0.3, "vignette": 0.4 }
```

Viewer test commands (`-ncViewerCommands`): `lens` (state), `lens panel on|off`, `lens select <row>`,
`lens up|down [big]`, `lens reset`, `lens off`, and `lens <field> <value>` with the field names above
(`dof on|off`, `f_stop`, `focus`). The status file has a `lens` object (settings, the lens on screen,
the focus distance in use, and the Volume report).

### Target HUD (`target_hud`)

The game's targeting HUD drawn over the replay camera: each unit's own HUD icon in the theme's friend or foe
colour, the game's target box on what the focus unit is after, lines from missiles to their targets (solid
once the missile's own seeker has the target, dashed before), labels and edge arrows. It is drawn on its own
canvas, so renders and viewer clips include it. A replay client knows every missile's target and seeker state
and every unit's designated targets (`Unit.RpcSetStationTargets`), so the overlay shows every lock and the true
positions; it has no pilot's radar picture, stale tracks or RWR warnings.

`target_hud` goes on a shot or at the root of the list (the default for every shot; a shot's keys win key by
key; a `then` shot uses its own or the root's). A string is the mode, `true` is `story`, `false` is `off`:

- `mode`: `story` (default when the field is there): the focus unit's fight in full (its designated targets,
  its missiles and their targets, missiles at it and their shooters), everyone else within 15 km as quiet small
  marks without labels. `missiles`: every missile in flight, its target and its line, and the launchers while
  their missile flies. `all`: every unit within range, all missile lines. `off`.
- `focus`: whose fight the story tells, in target syntax (`unit:221`, `name:Talamander`, `host`). Default: the
  shot's target; when that is a missile, its shooter.
- `side`: `both` (default) or a faction (`Boscali`, `Primeva`): only that side's units, the missiles it fired
  and their targets.
- `home`: the faction drawn friendly. Default: the recording player's side (the `player` annotation), so the
  colours do not flip when the camera cuts to an enemy.
- `labels` (true), `arrows` (true; story only: at most two, incoming missiles and the primary target),
  `size` (0.5 to 2.5, default 1), `units` (`metric`, default, or `imperial`).

```json
{ "target_hud": "story",
  "shots": [
    { "t": 215, "camera": "chase", "target": "unit:221" },
    { "t": 111, "camera": "orbit", "target": "unit:221", "target_hud": { "mode": "all", "side": "Primeva" } } ] }
```

Declutter: a unit taller than 8 % of the frame gets no marker (its lines still start there; a chased missile keeps
its marker); bystanders fade
from 10 to 15 km; at most 8 labels (4 in a vertical frame), missiles at the focus unit first; three or more
missiles of one shooter within 40 px share one label (`AGR-18 ×10`); a label sits right, left, above or below
its marker, never over another label or marker, and keeps its unit and spot from frame to frame; labels and arrows stay inside the safe
area (9:16: x 6-90 %, y 12-75 % from the top). New missiles flash for a second; a destroyed unit flashes,
fades and goes. `nr shots validate` reports an unknown mode, a size out of range, an unknown faction or a bad
focus as errors, and unknown keys or `arrows` outside story as warnings.

Viewer: **F4** opens the Target HUD panel (it turns the overlay on at story when it was off); Tab / Shift+Tab
pick a row (mode, side, home side, labels, size, arrows), PageUp / PageDown change it, Home resets it.
**Shift+F4** cycles the mode (off, story, missiles, all). The "Target HUD: <mode>" button at the end of the
camera row shows the viewer's mode; a click steps forward, a right click back, and hovering it shows "Target HUD
(F4)". It is part of the viewer UI, so H hides it and it is never in a clip. H does not hide the overlay. Viewer clips (C) and
Camera Studio paths keep the panel's settings as their root `target_hud`. Viewer test commands:
`targethud` (state), `targethud off|story|missiles|all`, `targethud side <faction|both>`,
`targethud home <faction|auto>`, `targethud labels|arrows on|off`, `targethud size <x>`,
`targethud units metric|imperial`, `targethud focus <selector|none>`, `targethud panel on|off`,
`targethud row <n>`, `targethud adjust +1|-1`, `targethud click [right]` (a click on the button through the
event system), `targethud hover on|off` (shows its hint; headless gamescope has no pointer).
While the viewer has the keyboard, F1-F4 no longer toggle the game's own debug panels (PerfDebug, the
performance and network panel, is on F4); `gamedebug` / `gamedebug off` report or clear them. The status file has a `target_hud` object (settings, source, focus, home side, marks, lines,
labels, the button's text, `button_rect` and `button_hint`, and the count of target-list messages seen). Render logs have a
`Target HUD <t>s (...)` line each replay second and `Target HUD RPC n: SetStationTargets ...` for the first
40 target-list messages.

Options of the `ride` camera (a camera holding formation with a unit), all optional:

- `offset`: `[x, y, z]` metres in the unit's own frame (x right, y up, z forward). Default off the right side, a
  little behind and above, scaled to the unit (about `[16, 3, -7]` for a fighter).
- Where it looks: `look_dir` `[x, y, z]` (a direction in the unit's frame), or `look` `[x, y, z]` (a point in the
  unit's frame), or `look_at` (another unit, same selectors as `target`). With none, it looks at the unit.
- `roll`: `"unit"` (the horizon banks with the unit, default), `"level"`, or a number from 0 (level) to 1 (unit).
- `lag` (0.12 s; 0 is rigid, which is what the viewer's R lock writes), `rot_smooth` (0.15 s), `look_smooth` (0.25 s), `min_agl` (1 m), `fov` (50).
  The unit's pose is filtered and the unit is drawn at that pose, so network jitter does not show.

Options of the `two_shot` camera (the target and a second unit in one frame), all optional:

- `second`: the second unit, same selectors as `target`. Default: the unit the target is fighting (the target of
  its newest missile, the shooter of a missile at it, its target list, else the nearest enemy aircraft). When the
  second unit is gone the camera holds for `second_hold` (2 s), then picks again.
- `side`: `left`, `right` or `auto` (chosen once, so the camera never crosses the line between the two).
- `distance` (2.5 times the target's size, at least 30 m) and `distance_max` (6 times `distance`): the camera backs
  off up to `distance_max` when the lens limit is not enough.
- `fov_min` (20) and `fov_max` (65): limits of the automatic lens. `margin` (0.3): spare frame around the two.
- `zoom` (1, up to 8): punch in. The lens is that many times longer and the camera that many times closer to the
  target, looking toward the second unit, so a distant second unit reads bigger while the target breaks frame.
  The viewer's Page Up and Page Down set it in the two-shot.
- `azimuth` (35 degrees off the line between the two), `elevation` (0.15 of the distance).
- `swing_smooth` (1 s) and `max_swing` (40 degrees per second): how fast the line between the two may turn, so the
  camera does not swing around when they pass close. `pos_smooth`, `look_smooth`, `zoom_smooth`, `min_agl`.

Both take the shake layers (`handheld`, `rumble`, `buffet`, `shake_speed`). When the target dies they hold on it
for `hold` seconds, then take `then` like every other camera. `nr shots validate` warns about an option on a
camera that does not read it.

```json
{ "shots": [
  { "t": 8,  "camera": "ride", "target": "unit:11627", "offset": [14, 2.5, -10], "roll": "unit", "fov": 55 },
  { "t": 15, "camera": "orbit", "target": "type:frigate", "fov": 45 },
  { "t": 26, "camera": "two_shot", "target": "unit:11249", "second": "unit:11627", "side": "auto",
    "then": { "camera": "orbit", "target": "unit:11249" } }
] }
```

Workflow for a custom cut:

```
nr shots make latest --event 12 --style victim_cut --out shots.json --json   # data.range is the clip range
# edit shots.json
nr shots validate shots.json --demo latest --json
nr render latest --range 35:51 --shots shots.json --json
```

## Render jobs

`nr render --dry-run --json` writes the job file and returns its path and the launch command without
starting the game. The job (`render-job.schema.json`) holds the demo path, size, shot list, HUD flag,
ffmpeg path, encoder, quality, the progress file path and one entry per range (`from`, `to`, `fps`,
`out`). Agents may write job files themselves and start the game with `-ncRenderJob <job>`; follow the
progress file the job names. `nr render --no-wait` does the launch and returns at once.

A failed render's `fix` says what to try and names the game's mod log (`<game>/BepInEx/LogOutput.log`)
and the job folder.

## The in-game replay viewer

`nr open <demo>` starts Nuclear Option in its normal, visible window with the replay viewer. The
player watches the match in the game at full quality, with sound, and records clips there. The game's
own **Replays** button in the main menu opens the same viewer without `nr`.

```
nr open latest --json                           # from the start
nr open latest --at 35 --focus 40 --json        # start at 0:35, focus the moment at 0:40
```

- `--at SECONDS` starts the viewer at that replay second (it skips ahead, then plays).
- `--focus SECONDS` selects the moment at that replay second and sets the clip in and out points
  around it. To open a moment, pass the clip start as `--at` and the moment time as `--focus`.
- The result has `demo`, `launch`, `dry_run`, `arguments`, `at`, `focus` and `clips_dir`.
  `--dry-run` prints the launch without starting the game. Without it, `nr open` fails with
  `game_running` while Nuclear Option is open.
- The game arguments are `-ncReplay <demo> -ncViewer [-ncAt S] [-ncFocus S] [-ncClipsDir <dir>]
  [-ncFfmpeg <ffmpeg>] [-ncQuality N] [-ncEncoder auto|nvenc|vulkan|x264]`, with game-side paths
  (Proton `Z:\...` on Linux) and seconds in invariant culture. The last three come from the settings
  (`ffmpeg_path` or the downloaded ffmpeg, `quality`, `encoder`); the plugin keeps them and the clips
  folder in its config, so launches from the game's own Replays menu use them too.
- `nr install` writes the same ffmpeg and clips
  folder into the replay plugin's config, `<game>/BepInEx/config/talamander.nuclearreplay.player.cfg`,
  section `[Viewer]`, keys `FfmpegPath` and `ClipsDirectory`, as game-side paths. It fills only keys
  that are missing or empty and never changes a value that is already set. `FfmpegPath` is the
  `ffmpeg_path` setting when that file exists, else the shared location
  `<game>/NuclearReplay/tools/ffmpeg/ffmpeg.exe`, even before the download. When only the config of an older version exists
  (`local.nuclearoption.context.replay.cfg`), it copies that to the new name first and fills the
  copy. So "Clip this" works in a game started from Steam right after the install.

Timeline jumps (0.6, `replay/src/ReplayPlugin.Seek.cs`, `SeekMath.cs`): a forward jump fast-forwards from where the
replay is, a backward jump reloads the mission and fast-forwards from the start, as before. While a viewer jump
fast-forwards, physics steps at 1/20 s instead of 1/60 s, only about 12 frames a second are drawn and the sound is
muted; the replay clock still moves 8/60 s a frame. Backward jumps reuse the recording already in memory and
reload as soon as the main menu is up. Clip recordings' own jumps and every render path keep the 0.5 behaviour.
Each jump logs `Jump A -> B s took W s: reload ..., fast-forward X replay s in Y s (Zx), ...`. Viewer test
commands: `seekturbo on|off` (off: the 0.5 jump, for comparisons), `seekfixed <dt>|0` (physics step while
jumping), `stopjump` (what Space does during a jump), `seekprofile on` (adds the time per player-loop phase to
the jump log line), `probe <t> <path>` (at replay time t: pause, write the units to `<path>.json`, a
screenshot to `<path>.png` and `<path>.json.done`), `dumpunits <path>`, and `seekstep <speed> [fps]`
(research: replay seconds per frame; 16 was no faster and less exact). The comparison method: pause at
the same replay time after a jump and after straight play, dump the units with `probe`, and compare them.

Keys in the viewer:

| Key | Action |
| --- | --- |
| Space | Play or pause. While a jump runs: stop it where it is |
| Left / Right | Skip back or forward 10 seconds |
| Up / Down, or + / - | Playback speed, 0.25x to 4x |
| F | Free camera: WASD to move, Q/E down and up, Shift to go faster, Ctrl to go slower (a tenth), hold the right mouse button to look, Ctrl + wheel focal length (mm), Alt + wheel focus distance |
| F3 | Lens panel. While it is open: Tab / Shift+Tab pick a row, PageUp / PageDown change it (Shift: bigger steps), Home resets the row |
| F4 | Target HUD panel (mode, side, home side, labels, size, arrows). While it is open: Tab / Shift+Tab pick a row, PageUp / PageDown change it, Home resets the row. Shift+F4 cycles the mode: off, story, missiles, all |
| 1 to 9 | Camera presets: cinematic chase, victim cut, missile follow, chase, orbit, flyby, cockpit, action cam, two-shot (the unit on screen and its opponent, or the Shift+B pick) |
| 0 | Ride-along. The first time it pauses and puts the free camera next to the unit on screen; fly it to the spot and press R. After that, 0 plays the ride-along |
| R | In the free camera: lock a ride-along on that unit (or the nearest one). During a ride-along: unlock it to place it again |
| Shift+R | Ride-along roll: the horizon banks with the unit, or stays level |
| [ and ] | Previous or next unit in the filter: aircraft, unless the unit list picked ground, sea or all |
| B | Unit list: type to search by callsign, player, type or side; Up/Down and Enter or a click targets the unit; Tab changes the filter; Esc closes. Players come first, then by type; destroyed units only with its Destroyed button |
| Shift+B | The unit list again, but the pick becomes the two-shot's second unit. It stays the second unit for later targets until the viewer command `second-clear` or a new pick |
| I / O | Set the clip in and out points |
| C | Record the clip: it plays at 1x in real time and is encoded at screen resolution, with the GPU encoder when one is available. C or Esc while recording stops it |
| H | Hide all UI |
| G | Show or hide the game's own HUD |
| F2 | Lighting panel. While open: Y time preset (as recorded, dawn, golden hour, dusk, night), PageUp/PageDown 15 min later/earlier, N haze, V weather, Z sun behind subject (moves the free camera, and a selected Camera Studio key, to the backlit side), Home as recorded |
| F1 | Help panel |
| Backspace | Leave to the main menu |

The game's main menu also gets a **Replays** button that lists the recordings, newest first. Rows show at
once from the file names, sizes and dates; mission, map, length, players and counts fill in from a background
reader, the rows on screen first. What it reads is kept in `<game>/NuclearReplay/replay-list-cache.txt`
(ReplayIndex: one line per recording, valid while the file's path, size and write time match), so the next
open reads only new or changed recordings. A missing or damaged cache file is rebuilt. Only the rows on screen
are built (the list is virtual), so hundreds of recordings scroll as smoothly as a few.

In the list, a click highlights a row (Watch, double-click, and Delete without ticks use it). The checkbox, or
Ctrl+click, ticks a row; Shift+click ticks the range from the last click; Shift on a checkbox gives the range
that box's new state, so a range can be unticked too. The header box and **Select all** / **Clear** tick or
clear every row, as does Ctrl+A. With rows ticked, **Delete** (or the Delete key) names how many and how big
and asks once more; the second press deletes them on a background thread with each recording's
`.shots.json` and `.path.json` (clips stay). Any that cannot be deleted stay ticked and the message names
each with why. The recording that is playing is never deleted.

Replays list test commands: `menu-button` (opens it), `menu-click <row> [shift] [ctrl]`,
`menu-check <row> [shift]` (the checkbox), `menu-all`, `menu-clear`, `menu-scroll <row>`,
`menu-pick <row or name>`, `menu-delete` (press Delete: once asks, twice deletes), `menu-watch`,
`menu-close`. The status file's `menu` object has the rows, how many are read (`detailed`, `pending`), the
ticks (`checked`, `checked_bytes`, `checked_rows`), `current`, `armed`, `deleting`, the note under the list,
and the timings of the last open: `rows_ms` (rows on screen), `details_ms` (every row read), `max_frame_ms`,
`list_ms`, `read_ms`, `from_cache` and `from_disk`.

The Lighting panel's settings stay through seeks and camera changes until the replay closes. Clips (C) record
with them (the clip's `job.json` gets them as its root `lighting`), and Camera Studio saves them with the path in
`<recording>.path.json` and restores them when the studio opens. A shot list's lighting keys win over the panel.
Test command: `light time 17.3|dawn|golden hour|dusk|night|recorded`, `light haze <x>`, `light weather <0-1>`,
`light behind`, `light recorded`, `light on|off`; the status file has a `lighting` object.

The viewer looks for ffmpeg in this order: `-ncFfmpeg`, the config `FfmpegPath` (when the file
exists), `<game>/NuclearReplay/tools/ffmpeg/ffmpeg.exe`, then `<game>/NuclearReplay/tools/ffmpeg.exe`.
The native Linux game (0.35) uses `ffmpeg` from PATH instead. When none exists, C asks first: "Clips
need ffmpeg, a free video tool, about 258 MB from github.com. Download now?" (Y/Enter yes, N/Esc
no). Yes downloads the same pinned build `nr` uses into that shared folder, with progress in the
overlay, then checks the SHA-256 and unpacks it off the game thread. Nothing is downloaded without
a yes.

Encoders: `auto` tries `h264_nvenc`, then `h264_vulkan`, then `libx264`. Under Proton, `vulkan`
encodes on the GPU where NVENC does not work.

Clips recorded with C are saved to `[Viewer] ClipsDirectory` (set by `-ncClipsDir` or `nr install`).
When it is empty they go to `<game>/NuclearReplay/clips`. File names are `<mission> m-ss to m-ss.mp4`
in whole replay seconds, with ` (2)`, ` (3)` and up when the name is taken
(`shared/Clips/ClipNames.cs`, the same scheme `nr render` uses).

The plugin also writes one folder per clip under
`<game>/NuclearReplay/viewer-clips/<yyyyMMddTHHmmssZ>-<6 hex>/` with a `job.json` (the render job
format plus `"source":"viewer"`, `camera_style` and `mission`) and a `progress.json` (`state` is
`recording`, `encoding`, `done` or `error`). The desktop app used to import these; nothing in this
repository reads them now, but scripts can.

## Preview frames

`nr preview` plays a clip range in the game in the background (muted, window moved off-screen unless
`--show-window`) and saves small JPEG frames: `latest.jpg` and `frame-NNNNNN.jpg` in `--out` (default:
`frames/` in the job folder; `--latest-only` keeps only `latest.jpg`). `--mjpeg PORT` also serves the
frames on `http://127.0.0.1:<port>/` (`0` picks a free port), with the newest frame at `/latest.jpg`.
`--commands` reads JSON commands from stdin, one per line (`play`, `pause`, `shots`, `range`, `seek`,
`restart`, `stream`, `quit`; `docs/PRODUCT-CONTRACT.md` section 4 in the source), and runs until
`quit`, end of input or an error. Without `--commands` it stops when the range ends.

The result has `stopped_by` (`ended`, `max_frames`, `quit`, `end_of_input`, `cancelled`, or the
plugin's final state), `frames`, `out_dir`, `latest`, `job_dir`, `job_file`, `launch`, `status` and,
with `--mjpeg`, `mjpeg` (the URL). `--simulate` uses the built-in stand-in for the game (see below).

## Moment pictures

`nr thumbs <demo>` takes one picture per launch and kill (a kill orbits the victim 0.4 s after the hit,
a launch chases the shooter 0.6 s after firing, with a level horizon) and one for the match card, in one background game run, and caches them under `<data>/thumbs/<recording key>/` as
`event-<index>.jpg` and `match.jpg`. Pictures already cached are skipped unless `--all`. `--list`
only reports the cache and never starts the game. The result lists `planned`, `missing` and each
picture's `out` path. `--no-wait` starts the game and returns; follow `progress.json` in the job folder.

`--simulate` uses a built-in stand-in for the game. It draws labelled test pictures marked "not game
footage". Simulated pictures go to a separate cache (`<data>/thumbs-simulated`). Use it to test
scripts without starting Nuclear Option.

Only one thing uses the game at a time. `nr preview`, `nr thumbs`, `nr render` and `nr open` fail
with `game_running` while Nuclear Option is open.

## Video encoder (ffmpeg)

Clips and renders need ffmpeg. The release zip does not include it. The game and `nr` use
one copy at `<game>/NuclearReplay/tools/ffmpeg/ffmpeg.exe` (plus `LICENSE.txt`), downloaded on
request from a pinned URL and checked against a pinned size and SHA-256 before it is unpacked. The
pin lives in `shared/Ffmpeg/FfmpegPackage.cs`; `nr ffmpeg status` prints it under `data.pinned`.
It is the Windows build on Linux too, because the game runs under Proton.

`nr` resolves ffmpeg in this order: the `ffmpeg_path` setting, the shared location, then
`ffmpeg/ffmpeg.exe` in the bundled folder (development builds only). `nr ffmpeg install` prints
NDJSON progress lines (`"type":"progress"`, `state` `ffmpeg`, `stage` `download`, `verify` or
`unpack`, `received`, `total`, `fraction`) and leaves no partial file behind when it fails.

```
nr ffmpeg status --json        # data.present, data.path, data.source, data.matches_pin
nr ffmpeg install --json       # download, verify, unpack; does nothing when already there
```

## Common error codes

| Code | Meaning and fix |
| --- | --- |
| `game_not_found` | Steam has no Nuclear Option install. Pass `--game-dir` or `nr settings set game_dir ...`. |
| `game_running` | Close Nuclear Option, then try again. Install, render and open refuse while it runs (`--dry-run` does not). |
| `ffmpeg_missing` | No video encoder yet. Run `nr ffmpeg install`, or set `ffmpeg_path` to a Windows `ffmpeg.exe` (also on Linux: the game runs under Proton). |
| `ffmpeg_download_failed` | The download did not finish (offline, HTTP error, stalled for 60 s). Nothing was kept; try again. |
| `ffmpeg_hash_mismatch` | The download has the wrong size or SHA-256. Nothing was installed; try again. |
| `ffmpeg_install_failed` | The game folder is not writable, or `ffmpeg.exe` is in use. Close the game and any render, then try again. |
| `install_failed` | The mod could not be installed. The `fix` says why; nothing is left half-written. |
| `launch_failed` | Steam did not start the game. Start Steam and sign in. |
| `render_failed` | The plugin reported an error. The `fix` says what to try and names the mod log and the job folder. |
| `thumbs_failed` | The plugin could not make the pictures. The `fix` names the mod log and the job folder. |
| `preview_failed` | The preview stopped with an error or the game closed before it started. The `fix` says what to try. |
| `no_thumbs` | Nothing to take pictures of (no moments, or every `--event` is invalid). |
| `demo_not_found`, `bad_event`, `bad_range`, `bad_start`, `bad_size`, `bad_fps`, `bad_style`, `bad_encoder`, `invalid_shots`, `bad_quality`, `bad_speed`, `bad_port`, `bad_max_frames`, `bad_key`, `bad_value` | Input errors (exit 2). The `fix` says what to change. |

`nr status` does not fail on a missing BepInEx or plugin; it lists each check with `ok` and a `fix`
(usually "run `nr install`"). Check `ready_to_render` before rendering.

## State and environment

- Settings (`settings.json`) live in `%APPDATA%\Nuclear Replay` on Windows and
  `~/.config/nuclear-replay` on Linux. Job files, logs and install backups live in `%LOCALAPPDATA%\Nuclear Replay` or `~/.local/share/nuclear-replay`.
- `NC_HOME=<dir>` puts all state under one folder (`<dir>/config`, `<dir>/data`). Use it for
  isolated runs.
- `NC_BUNDLED_DIR=<dir>` points to the plugin and BepInEx zip `nr install` uses. Without it `nr`
  uses `bundled/` next to the executable (`app/bundled/README.md`).
- `NC_LAUNCH_WRAPPER=<program>` (testing): for renders and pictures, `nr` runs
  `<program> <game arguments>` instead of `steam -applaunch`, and stopping the game kills only the
  process it started. Viewer launches (`nr open`) ignore it.
- `NC_VIEWER_WRAPPER=<program>` (testing): viewer launches (`nr open`) run `<program> <game arguments>` instead of Steam or the exe. Unset, they always go through
  Steam (the exe on Windows), even when `NC_LAUNCH_WRAPPER` is set. The value `headless` uses
  `NC_LAUNCH_WRAPPER` instead. `nr` never closes a viewer game.
- Log: `<data>/logs/nuclear-replay.log`, written by `nr`. The game's mod log is
  `<game>/BepInEx/LogOutput.log`.
- Recordings: `<game>/NuclearReplay/demos/*.ncdemo`. Hosts record each mission; clients record each server they join
  (`*-client.ncdemo`, header `recorded_as: "client"`, config `[Demo] RecordAsClient`).

## Historical names

The mod was called Nuclear Context before 0.5.0. Some names from that time stay on purpose, because
renaming them would break recordings, scripts or older installs:

- The demo file extension `.ncdemo` and the format id `nuclear-context-network-demo` in its header.
- The game arguments `-nc*` (`-ncReplay`, `-ncRenderJob`, `-ncFfmpeg` and the others).
- The environment variables `NC_*` (`NC_HOME`, `NC_BUNDLED_DIR`, `NC_LAUNCH_WRAPPER`, ...).

Old installs are read, never moved or deleted:

- `<game>/NuclearContext/demos` is listed next to `<game>/NuclearReplay/demos` (by `nr list` and
  the in-game Replays menu). `nr list --json` names it in `data.extra_dirs`. New recordings go
  only to `<game>/NuclearReplay/demos`.
- `<game>/NuclearContext/tools/ffmpeg/ffmpeg.exe` is used when the new location has no ffmpeg.
- On its first start each plugin copies the newest old config file (`talamander.nuclearcontext*.cfg`,
  then `local.nuclearoption.context*.cfg`) to `talamander.nuclearreplay.recorder.cfg` or
  `talamander.nuclearreplay.player.cfg` when the new file does not exist yet.
- `nr` copies `settings.json` once from the old `Nuclear Context` / `nuclear-context` state folders.
- `nr install` moves an old `BepInEx/plugins/NuclearContext` folder into the install
  backup. When BepInEx still loads an old plugin, the recorder stays off for that session and the
  game shows a warning.
- The command line tool was called `nc` before 0.5.0; it is `nr` now.
