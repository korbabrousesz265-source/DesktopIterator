# Five Pebbles Halo and room light

## Source evidence

- Local game artifact: Rain World `v1.11.8`, Steam Build `22785462`.
- `Assembly-CSharp.dll` SHA-256: `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`.
- REA decompilation: `Docs/arm-evidence/OracleGraphics.cs.txt`, `OracleGraphics.Halo` and `OracleGraphics.DrawSprites`.
- The standard Five Pebbles branch creates two circle sprites, 20 connection meshes and 100 memory pixels split across rings of 10, 30 and 60. The Halo only draws while the Oracle is conscious.
- Halo radii use `(3 + ring + push - 0.5 * averageVoice) * expand * 10` game pixels. The circles pulse and rotate; bits fill, fade and blink. Connection points start 300–500 px from room center, are clamped toward the arm rectangle, and may briefly light along a cubic curve.
- `OracleGraphics` creates a separate non-environmental `LightSource` with `HSL(0.1, 1, 0.5)`, radius 400 px and alpha from `SSOracleBehavior.working` for standard Five Pebbles.

## Desktop implementation

- `Assets/Scripts/OracleHaloGraphics.cs` creates the ring and connection geometry behind the puppet, arm and cable. Its simulation advances at 40 Hz and interpolates between render frames. A deterministic seed is available through `-previewArmSeed` for capture comparisons.
- `Assets/ShadersAdditiveGlow.shader` provides the additive vertex-color pass. `PuppetHeadGraphics` creates the Halo child after the head sprite stack is ready.
- The source color is represented as `(1, 0.6, 0)` and the room light uses a 400 px world radius. Halo decoration scale does not enlarge this room-light radius.

## Differences still open

- **CANDIDATE:** Desktop room-light alpha is a fixed `0.3` render control. The source uses `working`, whose equivalent belongs to the later AI stage; this value is not a reconstruction of `working`.
- **UNRESOLVED:** The Unity pet has no voice-frequency sampling, so the Halo radius currently uses a neutral voice contribution. Attention weight is deliberately not substituted for `averageVoice`.
- **UNRESOLVED:** The desktop scene has no Rain World room palette/background. The broad warm radial gradient is a visual stand-in for the room `LightSource`, not evidence of the exact SS room lighting response.
- The Halo is currently always rendered. Matching the source's conscious-state visibility is pending the AI state reconstruction.
- The shipped footage does not provide enough evidence to match the exact random seed or per-connection firing history. Geometry and cadence follow the decompiled update rules; individual pulses differ.

## Visual and build evidence

- Player build: `Iterator_Build/` (built and checked in a temporary output first).
- Build log: `Builds/OracleHalo-20261129/Build5.log`.
- 20-frame transparent-window capture at 10 fps: `Builds/OracleHalo-20261129/CaptureFinal/frame-0000.png` through `frame-0019.png`; `center-final.png` is the settled center pose.
- Side-motion capture at the same cadence, with the puppet pinned at `(0.8, 0)`: `Builds/OracleHalo-20261129/CaptureSide/frame-0000.png` through `frame-0020.png`; `side.png` is the settled frame.
- The installed `Iterator_Build/DesktopIterator.exe` was launched once more after replacement; `Builds/OracleHalo-20261129/ReleaseCheck2/release.png` was written and the process exited 0.
- These captures were checked for Halo/head attachment, motion across frames, and draw order behind the body and mechanical layers. The room-glow intensity remains a desktop tuning value pending the AI `working` signal and room lighting reconstruction.
