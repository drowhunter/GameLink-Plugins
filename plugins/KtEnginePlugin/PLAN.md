# KtEnginePlugin plan (WRC, Kylotonn engine)

_Status: plan only, no code yet. Last updated 2026-12-13._

## Summary

A new GameLink plugin, `KtEnginePlugin`, for the Kylotonn WRC games. It reads the shared memory block published by the community
[WRC Telemetry Patch](https://www.overtake.gg/downloads/wrc-telemetry-patch.38991/) through
`SharedLib/TelemetryHelper/MmfTelemetry<T>` + `MarshalByteConverter<T>`. No code is copied from the RaceRoom, RedOut or rFactor2 plugins.

WRC 9 is the first target. The patch publishes the same block for WRC 7, 8, 9, 10 and Generations, so the plugin can serve those
titles too. Scope is WRC titles only; other Kylotonn games and EA SPORTS WRC (already covered by `WRCPlugin` over UDP) are out.

Most of the work is in SharedLib: `MmfTelemetry` can't yet consume a seqlocked block that a game creates after the plugin starts.

## Decisions (2026-12-13)

| Question | Decision |
|---|---|
| One plugin for all KT titles, or WRC only? | WRC only. Start with WRC 9, other KT WRC titles once tuned. |
| SharedLib changes as opt-in config on `MmfTelemetry`, or a subclass? | Opt-in config on `MmfTelemetry`. Existing users are unaffected. |
| Include a yaw-rate input? | Yes. |

## Telemetry source

The patch replaces `PhysXCooking64_s.dll` with an injector that writes this packed (`Pack = 1`) struct to
`Local\WRC-8wSotWzFKAhBlbW10ZJBKaWMdWszbBXg`:

| Offset | Field | Type | Notes |
|---|---|---|---|
| 0 | sequence_number | uint32 | Odd while the game is writing |
| 4 | version | uint32 | 1 today |
| 8 | gear | int32 | Neutral = 1, first = 2 |
| 12 | velocity[3] | float | Left, up, forward, m/s (car frame) |
| 24 | acceleration[3] | float | Left, up, forward, m/s² |
| 36 | engine_idle_rpm | int32 | |
| 40 | engine_max_rpm | int32 | |
| 44 | engine_rpm | int32 | Doesn't match the in-game gauge (known patch issue) |
| 48 | suspension_travel[4] | float | FL, RL, RR, FR, metres |
| 64 | suspension_position[4] | float | 0 to travel, metres |
| 80 | unknown[4] | float | Per wheel, meaning unknown |

Total: 96 bytes. There is no orientation, angular velocity or world position, so pitch and roll are estimated and yaw is a rate only.

## SharedLib changes (`MmfTelemetry`), all opt-in

These come first, in their own PR, because RotoPlugin and RFactor2Plugin share the class.

1. **Seqlock read.** New `MmfTelemetryConfig.SequenceOffset` (`int?`, `null` = off). When set, `Receive()` reads the sequence, reads
   the struct, reads the sequence again, and retries (bounded) if it was odd or changed. On failure it returns the last good frame.
2. **Late open / reopen.** New `MmfTelemetryConfig.ReopenInterval` (`TimeSpan?`, `null` = off). While disconnected, `Receive()`
   retries `TryOpen()` at that interval instead of returning `default` forever, and releases the handle when reads fail.
3. **Staleness.** Expose `LastSequence` and `TimeSinceSequenceChange` (only meaningful with `SequenceOffset`), so a plugin can tell
   paused/menu from driving.
4. **Bug fixes found while reading** (behaviour-preserving for current callers):
   - `MmfTelemetryConfig(name, isCreator, isGlobal)` assigns `IsGlobal = IsGlobal`, ignoring the argument.
   - `TryOpen()` ignores the `Local\`/`Global\` scope that `CreateOrOpen()` applies; build the name the same way in both
     (only when the name has no scope prefix already).
   - `TryOpenAsync`: loop condition `result != 0 || cancelled` never exits once cancelled, it waits 4 s even after success,
     and `timeout = 0` cancels immediately. Fix or remove.
   - `Dispose()` disposes the mapping before the accessor; swap the order.
5. Re-check RotoPlugin and RFactor2Plugin build and behave as before.

## Plugin design

- **Folder:** `plugins/KtEnginePlugin`, scaffolded with the repo's `create-plugin` skill templates (csproj, plugin class,
  `KtEngineTelemetryData.cs`, `Config.cs`, `description.html`, profile, original images).
- **Metadata:** display name "WRC 9 FIA World Rally Championship" for the first release. Steam AppId 1267540 and process name
  `WRC9` still to be verified against an install. Supporting WRC 7/8/10/Generations later means deciding how GameLink's single
  `STEAM_ID`/`PROCESS_NAME` should handle several titles (separate exported `Game` classes sharing one reader is the likely route).
- **Transport:**
  `new MmfTelemetry<KtEngineTelemetry>(new MmfTelemetryConfig { Name = "WRC-8wSotWzFKAhBlbW10ZJBKaWMdWszbBXg", SequenceOffset = 0, ReopenInterval = TimeSpan.FromSeconds(1) }, new MarshalByteConverter<KtEngineTelemetry>())`
- **Read loop:** ~100 Hz background thread. Skip frames with `version != 1`; ease outputs to zero when the sequence has been stale
  > 250 ms (pause, menu, replay, game closed).
- **Config:** smoothing for estimated pitch/roll/yaw rate, suspension gain, gravity-compensation toggle for heave. No ports.
- **Patch handling:** `PATCH_AVAILABLE => false` at first. `description.html` links the patch and explains `InstallWrc10.bat`.
  The patch DLL is not redistributed. Later: `PatchGame()` could check for `PhysXCooking64_s_org.dll` and warn when it's missing.

## Inputs (property order = profile index)

| # | Input | Derivation |
|---|---|---|
| 0 | Speed | \|velocity\| × 3.6, km/h |
| 1 | Surge | accel.forward ÷ 9.81, G |
| 2 | Sway | accel.left ÷ 9.81, G |
| 3 | Heave | accel.up ÷ 9.81, minus 1 G if gravity turns out to be included |
| 4 | Pitch | Estimated: front vs rear average (position ÷ travel), scaled to degrees |
| 5 | Roll | Estimated: left vs right average (position ÷ travel) |
| 6 | YawRate | accel.left ÷ velocity.forward when forward speed > 2 m/s, else 0 (rad/s, smoothed) |
| 7 | RPM | engine_rpm |
| 8 | RPMPct | (rpm − idle) ÷ (max − idle) |
| 9 | Gear | gear − 1 (neutral = 0) |
| 10–13 | SuspFL / SuspRL / SuspRR / SuspFR | position ÷ travel, 0 to 1 |
| 14 | SuspVelocity | Plugin-side derivative (a stateless struct property can't hold it) |

Pitch, roll and yaw rate are estimates; the profile keeps them easy to turn down so G-force-only setups work.

## Default profile

Start from `Dirtrally2Plugin`'s `Default.yawglprofile`, remap every `input_index` to the table above, and verify outputs
independently (0 = yaw, 1 = pitch, 2 = roll). Conservative gains on pitch, roll and yaw rate.

## Testing

- **Unit tests** (`tests`, using `GameLink.Tests.Shared`):
  - `Marshal.SizeOf<KtEngineTelemetry>() == 96` and field offsets match the table.
  - Seqlock: a writer built from `MmfTelemetry` with `Create = true` holds the sequence odd mid-write; the reader never returns a torn frame.
  - Late open: reader starts first, writer creates the mapping later, reader connects within ~1 s.
  - Opt-in: with the new options unset, behaviour matches today.
  - Derived inputs (G, pitch/roll estimates, yaw rate, RPM %) against hand-built frames.
- **In-game with WRC 9** (Trevor's rig):
  - Does `acceleration.up` include gravity? Check at rest.
  - Signs of surge, sway, heave and yaw rate under braking, a left turn and a crest.
  - Does the mapping persist after the game exits?
  - Do the pitch, roll and yaw-rate estimates feel right?

## Work order

1. SharedLib `MmfTelemetry` opt-in features and fixes, with tests (own PR).
2. Scaffold `KtEnginePlugin`: struct, inputs, read loop; build.
3. Profile, description, images.
4. Tune in-game on WRC 9, then add the other KT WRC titles.

## Risks

- Game updates overwrite the patched DLL; a major update can break the patch for good. The plugin should say "no telemetry, is the
  patch installed?" rather than fail silently.
- Without real rotation data, rotation-heavy rigs (Yaw VR especially) will feel muted compared with DiRT Rally 2.0.
