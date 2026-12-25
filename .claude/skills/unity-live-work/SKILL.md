---
name: unity-live-work
description: Load for ANY task that reads or changes scene, prefab, Animator or Play Mode state in a LIVE Unity project via the cheburnexus MCP bridge tools (scene_*, prefab_*, animator_*, script_exec, code_write, asset_*) - building, editing, verifying, AND inspecting, auditing, reviewing or debugging GameObjects, components and wiring, prefabs, Animator controllers (states, transitions, parameters), spawners, UI, animation, physics, gameplay MonoBehaviours, Play Mode runtime behavior. Covers inspection order, verification depth scaled to what changed (static edit vs runtime behavior), verifying runtime behavior like a real player (not by teleporting), Unity physics/audio gotchas, per-frame code quality, lifecycle of spawned objects, and bridge rough edges. Complements, does not replace, `cheburnexus` (static code analysis) - load both when the task touches gameplay.
---

# Working in a live Unity scene

How deep to verify depends on what changed — pick the level in section 6 before you start.

## Tools

Use these before Bash/raw file edits; fall back to `script_exec` only for what they can't do, and say so.

| Tool | Use it for | Limits / fallback |
|---|---|---|
| `scene_list_objects`, `scene_get_object`, `scene_find_components`, `prefab_get` | Reading scene / prefab state | Add filters rather than paging blindly. Object references may carry declared_type, defined_at/defined_at_object (inherited from that prefab) and asset_overrides (ScriptableObject values differing from C# defaults), only when informative. Button on_click listeners may add target_type and defined_at/defined_at_object (a call inherited from the prefab). Project types and Button on_click handlers may add code_location (file:line) when they resolve exactly; a reference's declared_type may carry declared_type_location beside it. |
| `scene_create_object`, `scene_add_component`, `scene_set_property`, `scene_set_transform`, `scene_reparent`, `scene_delete_object`, `scene_batch`, `scene_save_scene` | Writing the open scene | Blocked in Play Mode. Unsaved until `scene_save_scene`. No prefab instantiation and no `onClick`/UnityEvent wiring: use `script_exec`. Struct fields (a ParticleSystem module) are a dotted `field`: `initial_module.start_size.scalar`, `emission_module.rate_over_time.scalar`, `shape_module.radius`. |
| `scene_set_render_settings` | Fog, ambient light, skybox material and sun of the active scene (the write side of `scene_get_render_settings`, same section names) | Only the fields you pass change; a bad value or a path that matches nothing changes nothing. Blocked in Play Mode. Unsaved until `scene_save_scene`. Use it instead of `script_exec` with `RenderSettings.*`. |
| `prefab_batch` (or `prefab_set_transform` / `prefab_set_property`) | Editing a prefab asset in one load-save cycle; ops include create/delete/reparent objects and add/remove components | Call `prefab_get` first. All-or-nothing. |
| `prefab_create` | Making a NEW prefab asset (optionally `ui` root, plus `ops` to build children/components in the same call) | Never overwrites: refused if the path exists. Missing folders are created. Use it instead of `script_exec` + `SaveAsPrefabAsset`. |
| `code_write` | Writing a `.cs` file | Waits for compile+reload and returns `compile` (status, errors). `code_restore` rolls back. Refused in Play Mode: `scene_play_mode` stop, write, play again. NEW file: omit `expected_hash`; pass it only with the hash from a read of an existing file, never invent one. |
| `scene_get_compile_status` | Waiting for compilation | Only needed with `wait_compile:false` or `compile.status` = `timeout`: poll until `ready` or `error`. If it reports reloading, call again shortly; do not sleep in a shell. |
| `get_file_content` | Reading any text file in the project, not only `.cs` | `.inputactions`, `.asset`, `ProjectSettings/*.asset` (e.g. `activeInputHandler` in `ProjectSettings/ProjectSettings.asset`). Change project settings via `script_exec` (`PlayerSettings` / `SerializedObject`). |
| `scene_get_logs` | Reading the Console | After a compile use `since_compile: true`. Read ALL errors (check `total_matching` / `has_more`). Filter with `level` (`error`, `warning`, `log`, ...). |
| `assets_refresh` | After a file was written with Bash/plain write (new `.cs`, asset) | Waits for compile+reload, returns `compile`. |
| `asset_move` / `asset_rename` / `asset_delete` | Moving, renaming or deleting asset files and folders (scripts, prefabs, textures, ...) under `Assets/`: the `.meta` and GUID go with them, so references survive | `script_exec` cannot do this (`AssetDatabase.MoveAsset`/`DeleteAsset` are blocked), and do not use shell `mv`/`rm` or edit `.meta` files. Never move a file by deleting and recreating it: the GUID changes and references break. Batch with `moves:[{from,to}]` / `asset_paths:[...]`; the call is checked first and nothing changes if any item is invalid. Read `status` per item, not Console text: an IDE sync (Rider locking a `.csproj`) can print an IOException while the move worked. `asset_delete` sends to the Trash, refuses non-empty folders without `recursive`, and refuses a referenced asset unless `allow_referenced=true`. No Undo: git is the safety net. Blocked in Play Mode. Code files recompile; the call waits and returns `compile`. |
| `asset_set_property` | Fields of a ScriptableObject or other data asset under `Assets/` (`.asset`): `field` + `value`, or `values` for several | Same field names and value formats as `scene_set_property` (dotted paths into structs). Saves the asset at once; blocked in Play Mode. Prefabs: `prefab_set_property`. Use it instead of `script_exec` with `SerializedObject`. |
| `animator_get_controller` | Reading a controller: parameters, layers (weight, blending, mask, sync), states, sub-machines, behaviours with fields, transitions, motions | `anim_clip_get` gives the full clip. |
| `animator_apply` | Editing a controller: parameters, layers, sub-state machines, states (path `Combat/Melee/Attack`), behaviours with fields, default state, transitions with conditions | `layer` picks the layer to edit (default base). Fall back to `script_exec` only for sub-machine entry/exit transitions and 2D blend trees. Blocked in Play Mode. |
| `tests_run` | Running Unity tests (EditMode or PlayMode), optional `assembly` and `test_name` | One call starts the run and waits for the result (see the `unity-tests` skill). Never run tests through `script_exec`. |
| `script_exec` | Fallback for what tools can't do | Check `has_errors` (and `error_log_count`) first: HTTP success does not mean the script succeeded. Then read `compile_errors`, `runtime_error`, `logs[]`, then `scene_get_logs`. It saves nothing: save the scene / assets yourself. |

## 1. Order of work

1. **Clarify before building.** If the task leaves open decisions that change structure or scope
   (counts, placement, lifetime/despawn, 2D vs 3D, which architecture: DI/factories/pools) — ask
   before building. Look in the project yourself first — never ask what you can find by looking.
   Ask in one batch of questions to the user (up to 4 questions, concrete options, recommended option
   listed first); if the answers leave something unclear, ask another round. If the task is already
   clear, don't ask. If nobody can answer (non-interactive run), pick sensible defaults and list
   them as explicit assumptions in the final report.
2. If the prompt carries **Project knowledge cards**, follow them and skip this search.
   **Follow the project's architecture, not the textbook.** Before writing gameplay code, find how
   THIS project already does it: the project's DI container / installers, factories, object
   pools, base classes, event bus, folder/naming conventions. Use cheburnexus tools:
   `find_class "Installer"`/`"Factory"`/`"Pool"`, `who_implements` on `IFactory`/`MemoryPool`/similar
   interfaces, `get_class_deps` of a similar existing feature. Follow what you find; a `project-*`
   skill, if present, overrides this skill. `script_exec` is for editor-time scene setup (placing
   objects, wiring references) — it is not a substitute for the runtime architecture. If the task
   spawns/destroys often and the project has no pool, ask whether to add one.
3. **Look before you touch, but scope the look to the task.** For a task about one object/zone,
   a filtered `scene_list_objects` or a point lookup beats a full dump — don't start with
   `get_files` (whole project listing) or `scene_tree_get` on the whole hierarchy as a first move,
   and don't fetch the tree and then pull each object one-by-one for information the tree already
   gave you (pick one or the other). A full tree/file dump is legitimate when the task genuinely
   needs it, but it's expensive early in a session — reach for the narrow tool first. If the task
   is about layout or visuals (Level 2+), also grab `scene_get_snapshot` for a screenshot —
   actually look at the image, don't infer layout from names alone.
4. **Check the environment where the object will act**, not just the object itself: is there a
   floor/collider along the whole path it will move, what scale is it at, where does the camera
   point. A trigger zone placed correctly still fails the task if the character walking toward it
   falls through a gap in the floor first.
5. **Write code** with `code_write` (creates missing parent folders itself — no need to `mkdir`
   first).
6. **Compilation**: `code_write` already waited: read `compile` (`ready` or `error`; on `timeout` poll
   `scene_get_compile_status`). Fix errors with another `code_write`. Check the Console (`scene_get_logs`) after every
   compile, not only after Play Mode. If Unity is (re)started while
   the project has compile errors, it opens in Safe Mode and the bridge will not connect — so fix
   compile errors before any restart, and never edit scene/prefab YAML blind as a workaround.
7. **Fewest calls.** One object with several properties is ONE call, not one per field: `scene_set_property` `values` (several fields of one component), `scene_add_component` `values` and `scene_create_object` `components: [{type, values}]` set fields when the thing is created. Writes answer short (ok, path, field old -> new); `verbose: true` gives the full object. For several plain scene edits, `scene_batch` is the first choice: one call, one undo step, all-or-nothing, and `$<id|index>.<path>` references to earlier results. Past that, one `script_exec` that creates, adds and wires everything is cheaper still; it stays for logic the 8 scene ops cannot express (e.g. `onClick`/UnityEvent wiring, computed placement). Do not re-read an object after a write: the answer already says what changed.
   **Change and look in one call:** `script_exec` with `then_snapshot` (`{}` = defaults) returns the
   screenshot in the same answer; do not follow a `script_exec` with a separate `scene_get_snapshot`.
   **Click, wait, read in one call:** `play_input` with `then` (see section 2), not `play_input` + `play_wait` + a read.
8. `scene_save_scene`, then verify at the level from section 6. After writing settings (via `script_exec` etc.):
   save (`AssetDatabase.SaveAssets()` / scene save), then read back from the saved state and
   report the actual values. Reading back the in-memory object you just wrote proves nothing.
9. **Anything you spawn must also die.** If the task creates objects at runtime (spawners, pools,
   projectiles, VFX), plan how they get destroyed or recycled *before* you call it done — an
   uncapped `Instantiate` loop with no matching `Destroy`/pooling is a leak, even if the task text
   never says the word "despawn".

## 2. Verify like a real user (the main point of this skill)

This section is Level 3 (see section 6): use it for changes that only show at runtime. A static scene/UI edit needs no Play Mode.

The single most common way a scene edit looks done but isn't: checking it by **teleporting** —
`script_exec` code that writes `transform.position = ...` directly — instead of moving the object
the way the player actually will. Teleporting skips exactly the gaps that break the task: a
missing floor collider, a wall in the way, a collider that doesn't reach far enough.

- Drive the object through several real frames using the same method the player/game will use:
  `CharacterController.Move`, `Rigidbody.MovePosition`/velocity in `FixedUpdate`, or whatever input
  method the object's own script exposes — not a one-shot position write.
- Enter Play Mode with `scene_play_mode state=play`, then let time pass with `play_wait` instead of
  polling: `frames`, `seconds` (game time), or `until` a condition (a log line, an object
  existing/active, a component field `op` value; `until` always comes with `timeout_ms`). It keeps the Editor ticking while its window is
  unfocused and returns `met` plus the last observed `value`; a timeout is `met:false`, not an
  error. `frame_count` in its reply shows frames really advanced (a frozen count with
  `is_playing=true` means a paused game).
- If the task spawns objects over time, watch the count, not just behavior: poll
  `scene_list_objects`/count across several points in the run. A count that only grows is a leak —
  confirm destroyed/pooled objects actually disappear, don't just assume the `Destroy` call you
  wrote is being reached.
- Read values **while it's happening**, not just before/after: poll a script's public field (e.g.
  current speed, a counter, a flag) across several `script_exec` calls during the run, and check
  `scene_get_logs` for the `Debug.Log`s the code already emits.
- Take a `scene_get_snapshot` during Play Mode and actually look at it — a screenshot catches
  things (wrong scale, object stuck, wrong camera angle) that reading field values never will.
- **Play it like a player with `play_input`:** `key`/`keys` (+ `mode` press | hold with
  `frames`/`seconds` | down | up) and `mouse` {x,y,button,mode: click | move (hover, aim) | down | up | hold | drag + `to`, `seconds`/`frames`} need the **new Input System** as an active
  input handler. On an old-Input-Manager project they answer 409 `input_system_unavailable` — the old
  `Input.GetAxis` cannot be faked; drive movement by calling the object's own movement
  method/coroutine across frames via `script_exec`, not by writing the resulting position.
  Always read its `warnings`, `focused` and `input_behavior` before trusting the input: an unfocused Editor may drop it before an action sees it. If a key has no effect, check that the game's `InputActionAsset`/actions are enabled before suspecting the tool.
  `ui_click` (a UI object path) works with **both** backends and returns `warnings` if a real click
  would not work (not interactable, blocked by another object). Then check the effect with
  `play_wait until` a field or log, not by assuming. Put the wait and the read in the same call: `play_input` with
  `then: {wait: {seconds | until + timeout_ms}, read: {code | logs: true | snapshot: {width, quality}}}`. A click's
  effect can finish before `play_wait` starts, so for logs (when not using `then`): `play_input` → take its `log_seq` → `play_wait until {"log_contains":"...",
  "since_seq":<log_seq>}` (also accepts a seq from `scene_get_logs`).
- Do not hand-edit `.unity`/`.prefab` YAML while the scene is open in the Editor — only through the
  bridge tools. A direct file edit while Unity has the scene open pops a "Reload?" dialog on the
  owner's machine; every bridge tool call instead happens *inside* the running Editor process, so
  Unity never sees it as an external change.

**A Level 3 runtime scenario counts as verified when:** the object reached the zone by moving through the actual
path (not teleport), the expected state change was observed *during* the run (not assumed from
config), logs/snapshot back it up, and you tried at least one edge case relevant to the task (e.g.
re-entering, leaving, or the object approaching from outside the zone rather than spawned inside
it).

## 3. You'd assume X, but it's actually Y (Unity trap table)

| You'd assume | What actually happens |
|---|---|
| A trigger fires whenever two colliders overlap | It only fires if **at least one** of the pair has a `Rigidbody` (or is a `CharacterController`); two plain static colliders never raise `OnTriggerEnter` at all. |
| 2D and 3D physics interact | They don't — a `Collider2D`/`Rigidbody2D` never triggers callbacks against a 3D `Collider`/`Rigidbody`, and vice versa. Mixing them silently does nothing. |
| Any mesh collider works with a Rigidbody | A **non-convex** `MeshCollider` on a `Rigidbody` is silently ignored by the physics engine for most interactions — no error, no log, just doesn't collide right. |
| Filtering by tag is the safe way to identify "the target" | A tag has to already exist in TagManager or the read/compare silently fails or throws — filtering by **component type** (`GetComponent<YourScript>()`/`GetComponentInParent<T>()`) is more robust and self-documenting. |
| `OnTriggerExit` always fires when something leaves | It does **not** fire if the object is destroyed or disabled while still inside the trigger — only on an actual boundary crossing. Track occupancy defensively (e.g. clear state in `OnDisable`/`OnDestroy` too) if that matters. |
| An `AudioSource` needs an imported audio file | You can generate an `AudioClip` at runtime with `AudioClip.Create` + `SetData` — useful when no asset exists yet (check with `asset_list types:["AudioClip"]` first). |
| A newly added `AudioSource` is silent until you press play | Check `playOnAwake`, `loop`, and starting `volume` explicitly — a source can play immediately at full volume on scene load if you don't set these. |
| Changing a value instantly is fine | For anything meant to look smooth (volume, movement, a fade), step it over time with `Mathf.MoveTowards`/`Lerp` driven by `Time.deltaTime`, not a single assignment. |
| A spawner is done once it spawns correctly | Nobody destroys what nobody watches: spawned enemies/projectiles/VFX with no despawn/pool logic accumulate silently and both the agent and a quick glance at the scene can miss it — check the object count over time in Play Mode, not just at t=0. |
| The Editor keeps ticking Play Mode at full speed no matter what | It throttles when the Game/Editor window loses focus — `frame_count` can freeze while `is_playing=true`. `play_wait` and `play_input` keep it ticking while they run; for other polling set `Application.runInBackground = true` (via `script_exec`) and restore it. |
| Reusing an existing prefab/material/ScriptableObject for your task is fine | Other scenes/features may already depend on it, and changing it breaks them silently. Don't modify a shared existing asset to fit your task - check where it is used first and create your own if needed. The prefab tools refuse a prefab used by 2+ other scenes/prefabs; then ask the human whether to edit the shared one or make a copy, and pass `allow_shared=true` only after they agree. |
| A `CharacterController` raises `OnCollisionEnter` | It never does — use `OnControllerColliderHit`. Don't add a `Rigidbody` just to get the callback. |
| Any two colliders with a Rigidbody collide-callback each other | Kinematic-vs-kinematic and kinematic-vs-static collisions don't fire (two kinematic *trigger* Rigidbodies do). |
| A 2D-suffixed callback (`OnCollisionEnter2D`) works on 3D objects | A callback with the wrong dimension suffix silently never runs, and vice versa. |
| `AddForce` always moves a Rigidbody | Once the body has settled it is sleeping and the force does nothing — call `WakeUp()`. If everything is frozen but raycasts still work, `Time.timeScale` is 0. |
| A raycast that misses means nothing is there | Check: origin inside the collider, `layerMask`, triggers ignored by default (`QueryTriggerInteraction.Collide`), inactive/disabled collider, backfaces. |
| Fast objects always collide | They tunnel — use Continuous Speculative on the Rigidbody, or a `SphereCast`. |
| Writing `transform.position` is seen by physics queries at once | Not in the same frame — call `Physics.SyncTransforms()` before querying (not every frame). |
| `Physics.IgnoreCollision` stays set | It is lost after `Destroy`/pooling — re-apply in `OnEnable`, or prefer the Layer Collision Matrix. |
| `Physics.Simulate` is a good way to test callbacks | Stepping physics by hand doesn't match the real loop — verify callbacks in real Play Mode. |

## 4. Code quality in per-frame methods

- No allocations inside `Update`/`FixedUpdate`: no `new`, no LINQ, no string concatenation, no
  `GetComponent`/`Find` called every frame — cache references once (`Awake`/`Start`) and reuse
  the field.
- Move a `Rigidbody` via `MovePosition`/`velocity` inside `FixedUpdate`, not by writing
  `transform.position` from `Update` — a `CharacterController` should be moved via its own `.Move()`.

## 5. Rough edges of our own tools (cheburnexus bridge)

- `scene_tree_scan` refuses (409 `scan_refused`) if there's no scene with a saved path open (e.g.
  only Unity's default "Untitled" scene) — open or save a scene first, the error message names
  which specific precondition failed.
- After `code_write` (or entering Play Mode), Unity does an async domain reload. A bridge call made
  during that window can come back `503 interrupted_by_reload` (or `reload_in_progress`) — this is
  not a failure of your edit, just retry the call once the reload settles (poll
  `scene_get_compile_status` for `ready`).
- **Writing several files in a row with `code_write`:** the first write can trigger a reload that
  interrupts the later writes in the same batch (`interrupted_by_reload`) — check *every* result
  individually, don't assume success from the first, and re-write whichever files came back
  interrupted.
- `scene_get_object`/`scene_diagnose_object` accept `instance_id`/`global_id` directly — the same
  ids `scene_create_object`/`scene_list_objects` already return. No need to look up a separate
  `path` or wrap the id yourself.
- `503 main_thread_busy` means the Unity main thread didn't get to your call (a modal dialog is
  open, or the Editor is busy) — check the response's `may_have_applied`: `false` means the action
  was **not** applied, safe to retry once; `true` means check current state before retrying. Don't
  spin retrying on this error — if it repeats, stop and ask the user to check the Unity window for
  a stuck dialog.
- **TMP trap:** for TextMeshPro import, see the `unity-ui-work` skill from the Library (never use the menu item; it blocks the main thread).
- `script_exec` cannot use reflection (sandbox). To read a private/protected runtime field in Play Mode use `play_wait` `read`: `{"read":[{"path":"Weather","component_type":"WeatherBootstrap","field":"_model._time.Current.HourOfDay"}]}` returns `values` at once (no condition, reads non-public fields too); a bare field path with `until` reads until's same object+component, and `read` returns the values when the wait ends. Do not fake a read with an always-true `until`.
- If you flip a project setting to test something, record the old value and restore it.
- The static index refreshes itself after compiles and scene/prefab/asset changes; for a moment it
  can lag behind (`get_summary` reports its age). If you need fresh cross-file facts right after
  your edits, call `reindex` - it waits for the run in progress.
- `script_exec` compiles a statement body, not a whole file: `return X;` to get a value back,
  `using` at the top is fine, but there's no separate class/method scaffolding — keep it to the one
  block you need.
- `scene_get_snapshot` only works with a live Editor (it renders the camera, in Edit or Play Mode)
  and returns 409 `no_camera` if no enabled camera exists — this is the only screenshot tool in the
  catalog (there is no separate "game view" vs "scene view" pair, one tool covers both modes).

## 6. How much to verify (pick the level by what changed)

- Pick the level by what you changed, not by how simple the task feels. Levels add up: Level 3 includes 1 and 2.
- If unsure between two levels, take the higher one. If you skipped a check of your level, say so in the report.
- Example: "Button color → Level 2 (snapshot in Edit Mode). New enemy spawner → Level 3."

**Level 1 — always, for any write:**

- [ ] Code compiles clean (`compile.status` = `ready`) and `scene_get_logs` with `since_compile: true` shows no new errors.
- [ ] Changed scene/prefab/assets saved (`scene_save_scene`, check `was_dirty`).
- [ ] Assets moved/renamed/deleted only via `asset_move`/`asset_rename`/`asset_delete` (GUIDs intact).
- [ ] No shared asset changed without listing its users.
- [ ] Code follows the project's DI/factory/pool conventions.
- [ ] Assumptions listed if you didn't ask.
- [ ] Partial results reported honestly: what was skipped or not verified is listed — never "done" with leftovers.

**Level 2 — the scene, a prefab, UI or anything visible changed (layout, colors, materials, wiring, object placement). Plus:**

- [ ] The change was inspected narrowly before writing (filtered lookup, not a full dump).
- [ ] A `scene_get_snapshot` taken after the change and actually looked at. Edit Mode is enough: a static visual change needs no Play Mode.
- [ ] Settings/fields read back from the saved state.
- [ ] Bridge tools used rather than `script_exec` where a tool exists.

**Level 3 — runtime behavior changed (gameplay scripts, physics, triggers, input, animation transitions, spawners, anything that only shows in Play Mode). Plus everything in section 2:**

- [ ] Moved through real frames, not teleported; the path checked for gaps (floor/walls/scale).
- [ ] Values read during the run (`play_wait` `until`), a mid-run snapshot taken and looked at, logs checked.
- [ ] At least one relevant edge case tried (re-entry, exit, approach from outside).
- [ ] If anything is spawned: object count checked over time in Play Mode, not just at the start.
- [ ] No per-frame allocations or repeated `GetComponent`/`Find` left in `Update`/`FixedUpdate`.
- If the project's "I test it myself" knowledge card is on, skip Play Mode and instead give the user a "How to check" list, as that card says.
