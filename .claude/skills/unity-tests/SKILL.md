---
name: unity-tests
description: Use when running Unity tests (EditMode or PlayMode) after writing or changing tests or the code they cover - call the tests_run tool, do not hand-write a runner or run tests through script_exec.
---

# Running Unity tests

A ready runner is built into the plugin (needs `com.unity.test-framework`). ONE call of the `tests_run` tool runs the tests and waits for the end on the server:

```json
{}
```

   No arguments = all EditMode tests. `state` in the answer is `finished` when the run is over; `result` is then the final test result.
   `state: running` means the wait ran out (tests still running): call `tests_run` again with no changes, it waits for the SAME run
   (while a run is in progress the filters of the new call are ignored, the answer says so in `note`).
   An error answer (`tests_not_started`: compile errors, a script change not compiled yet, Play Mode) = fix that first
   (`scene_get_compile_status` ready), then call `tests_run` again.
   Result line: `status=done|incomplete|cancelled|no_tests_found discovered=N pass=N fail=N skip=N inconclusive=N run_id=<id> started_at=<UTC ISO>`, then each failure (name, message, top of stack).
   `status=incomplete` carries `finished=N` (`status=incomplete discovered=N finished=N pass=N ...`): the run ended before every discovered test ran.
   `discovered` and `pass`/`fail`/`skip` count LEAF test cases only: a suite, fixture or assembly node is not a test and is never counted.
   `no_tests_found discovered=0` means the filter matched NO test - nothing was verified. A gate must treat it as a FAIL, never as ok;
   only `status=done` with `fail=0` (and `discovered>0`) is green. The line names the assembly/test_name filter that matched nothing, and when
   the assembly name is not compiled/loaded it also says `assembly '<name>' is not compiled in this project`.
   `run_id` is a short id string, not a number; `started_at` is UTC ISO. After a repeated call compare `run_id`: a different id is another run's text.

Filters (all optional): `{"mode":"EditMode","assembly":"<asm>","test_name":"<filter>"}` -
mode `"EditMode"` or `"PlayMode"`, test assembly NAME (no .dll), full test name (or a fixture).

## PlayMode

`{"mode":"PlayMode"}` Unity enters Play Mode itself and the domain reloads - expected, results are
kept in files. The wait on the server waits the reload out; if it ran out, call `tests_run` again.

To stop a run, call `script_exec` with `{"code":"return DrevoTests.Cancel();"}` (main code, not `poll_code`); a test stuck in an infinite loop on the main thread cannot be cancelled - only between tests.

## Don't

- Don't write your own TestRunnerApi runner or any temp file in Assets for this, and don't run tests through `script_exec` (`DrevoTests.Run` there compiles a script for nothing).
- Don't use `play_wait`, `sleep` or `scene_get_logs` to wait - `tests_run` waits itself.
- Don't search console logs or `Temp/` for results - the `tests_run` answer is the only place.
- Don't enter Play Mode for EditMode tests (causes reloads).
