# Five Pebbles Halo and room light

## Source evidence

- Local game artifact: Rain World `v1.11.8`, Steam Build `22785462`.
- `Assembly-CSharp.dll` SHA-256: `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`.
- REA decompilation: `Docs/arm-evidence/OracleGraphics.cs.txt`, `OracleGraphics.Halo` and `OracleGraphics.DrawSprites`.
- The standard Five Pebbles branch creates two circle sprites, 20 connection meshes and 100 memory pixels split across rings of 10, 30 and 60. The 100 pixels pulse on the rings; the separate 20 cubic connection curves flash and fade. The Halo only draws while the Oracle is conscious.
- Halo radii use `(3 + ring + push - 0.5 * averageVoice) * expand * 10` game pixels. The circles pulse and rotate; bits fill, fade and blink. Connection points start 300–500 px from room center, are clamped toward the arm rectangle, and may briefly light along a cubic curve. `DrawSprites` passes `stuckAt`, `handle`, `center + direction * Radius(2)`, and `center + direction * 400` to `Custom.Bezier`; the native mesh therefore uses the room point and the 400 px radial point as its endpoints, with the Halo-radius point as a control point.
- `OracleGraphics` creates a separate non-environmental `LightSource` with `HSL(0.1, 1, 0.5)`, radius 400 px and alpha from `SSOracleBehavior.working` for standard Five Pebbles.

## Desktop implementation

- `Assets/Scripts/OracleHaloGraphics.cs` creates the ring and connection geometry behind the puppet, arm and cable. Its simulation advances at 40 Hz and interpolates between render frames. Connection firing, decay, 20 samples and 30%-span mesh quads follow the source update/draw structure. The desktop curve endpoint is moved to the outer Halo radius, with the fixed room point as its other endpoint, to match the requested visible attachment. This endpoint change is a deliberate desktop adaptation; it is not the native `Bezier` endpoint arrangement above. A deterministic seed is available through `-previewArmSeed` for capture comparisons.
- `Assets/ShadersAdditiveGlow.shader` provides the additive vertex-color pass. `PuppetHeadGraphics` creates the Halo child after the head sprite stack is ready.
- The source color is represented as `(1, 0.6, 0)`. The broad warm desktop radial overlay was removed; the 400 px source `LightSource` remains documented but is not drawn in this transparent-window pass.

## Differences still open

- **UNRESOLVED:** Source room-light alpha uses `working`, whose equivalent belongs to the later AI stage. The desktop currently omits this broad light pass.
- **UNRESOLVED:** The Unity pet has no voice-frequency sampling, so the Halo radius currently uses a neutral voice contribution. Attention weight is deliberately not substituted for `averageVoice`.
- **UNRESOLVED:** The desktop scene has no Rain World room palette/background, so it does not reproduce how the native `LightSource` illuminates the SS room.
- The Halo is currently always rendered. Matching the source's conscious-state visibility is pending the AI state reconstruction.
- The shipped footage does not provide enough evidence to match the exact random seed or per-connection firing history. Geometry and cadence follow the decompiled update rules; individual pulses differ.

## Visual and build evidence

- Player build: `Iterator_Build/` (built and checked in a temporary output first).
- Build log: `Builds/OracleHalo-20261129/Build7.log`.
- 20-frame transparent-window capture at 10 fps: `Builds/OracleHalo-20261129/CapturePulseFix/frame-0000.png` through `frame-0020.png`; `settled.png` is the side pose at `(0.8, 0)` with no broad ambient overlay.
- The installed `Iterator_Build/DesktopIterator.exe` was launched after replacement; `Builds/OracleHalo-20261129/ReleaseCheckPulseFix/release.png` records the prior pass, before the latest curve-mesh shape update.
- These captures were checked for Halo/head attachment, motion across frames, and draw order behind the body and mechanical layers. The source `working` light remains unimplemented until the AI state and room lighting are reconstructed.
