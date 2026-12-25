---
name: cheburnexus
description: Use when working on THIS Unity project - understanding code (architecture, classes, dependencies, who-calls/usages, cycles, findings), editing code, auditing/reviewing, loading project context, or inspecting live Unity state for analysis (structure, wiring). For ANY work with the live scene, prefabs, Animator or Play Mode - including just inspecting or auditing - also load the unity-live-work skill first. Query the cheburnexus MCP tools before reading source files directly or grepping blindly.
---

# Analyzer-first for this Unity project

This project ships the **Cheburnexus** MCP server. It is a queryable
static + runtime index of the codebase and the open Unity Editor. Treat it as the
primary lens on the code; reach for raw `Read`/`Grep` only after the analyzer has
located the target (or for files it does not model).

In this chat, use `chat_ask` for questions with choices. It shows the questions in the CheburNexus
chat and in the Scene view box; the owner's answer comes back here as the next message. If the tool is
unavailable, ask in a chat message and wait for the owner's answer before acting on the choice.

**Why not just read files:** the analyzer sees Unity *serialized wiring* —
prefab/ScriptableObject references, inspector bindings, DI installers — that a text
search cannot. A class with "0 usages" in source is routinely alive through
inspector wiring. Grepping alone gives wrong answers here.

**Free plan:** `get_class_deps` and `who_calls` withhold call and inspector-wiring edges and
say so in a note (`_notice`, or `note` in `who_calls`). If you see such a note, do not conclude a class is unused - check prefab/scene
usage another way (`who_uses_asset` on the script) or state that the answer is incomplete.

**Never grep the export.** The analyzer writes `Library/CheburNexus/idx/main.cxi`
as its internal index — do NOT `Grep`/`findstr`/read it directly. Query the same data through the
tools (`find_class`, `who_calls`, `get_summary`); the raw JSON is neither faster nor complete.

**The index refreshes itself.** Unity re-runs the analysis after every compile and after scene,
prefab or asset changes. A `_stale` field is present on every response (`{ageMinutes, dirty, ...}`);
the index is stale only when `_stale.dirty` is true (also check `_freshness.state` when present) -
then call `reindex` (it waits for the run in progress or starts one). Never ask the user to click
Analyze.

## Before you delete, rename or change a method: ask `who_calls` first

This is mandatory, not a tip. A `UnityEvent` (Button.onClick, custom events) wired in the
Inspector stores the method **by name** in a scene or prefab. If you delete, rename or change
the signature of that method, the project still compiles with zero errors and the button
silently stops working. Neither the compiler nor a grep over `.cs` shows it.

- Before touching a method (also "remove unused methods", "rename handler", "change parameters"):
  call `who_calls` on it and read **both** kinds of callers: code and `inspector`
  (the scene/prefab, the owner component, the event field, the object path).
- A method with 0 callers in code but an `inspector` caller is **alive**. Do not delete it.
  Rename or re-sign it only together with the wiring, and say so to the user.
- Do not replace this with `grep m_MethodName` or your own `script_exec` scan: it matches
  by name only and mixes classes that share a method name.
  `who_calls` resolves the target script and class.
- If `who_calls` carries a Free-plan note (calls hidden) or `_stale.dirty` is true, do not
  conclude "no callers": call `reindex` or state that the answer is incomplete.
- After the edit, tell the user which Inspector bindings you found and what you did with them.

## When to use which tool

- **Orient:** `get_summary` — files, dependencies, findings, packages, entry points.
- **Find code:** `find_class` → `get_class` (facts + connection counts) →
  `get_class_deps` (the actual dependency edges, incl. Unity wiring origin).
- **Usages / blast radius:** `who_calls`, `get_class_deps direction=in`.
- **Health:** `get_findings`, `get_cycles`, `get_metric_outliers`.
- **Edit code:** locate target + blast radius via `who_calls` / `get_class_deps`
  before changing; write with `code_write` (paid plans; it waits for the compile and reports errors, `expected_hash` guards against stale content) rather than blind edits.
- **Load context:** `get_summary` first to orient before broad file reads.
- **Live Unity:** `scene_*` tools (hierarchy, components, runtime rects, logs) —
  the **only** way to inspect runtime state; source files hold none of it.

## Worked example

User: *"Is `EnemySpawner` still used anywhere?"*

Analyzer-first:
1. `find_class EnemySpawner` → get its FQN.
2. `get_class_deps fqn=... direction=in origin_filter=serialized` → the prefab/scene wiring
   edges (the default answer omits `origin`; `output_mode:"full"` shows it on every edge).
3. Only then, if needed, `get_file_content` on a specific site.

A blind `grep EnemySpawner` would miss prefab/scene references and could wrongly
conclude it is dead.
