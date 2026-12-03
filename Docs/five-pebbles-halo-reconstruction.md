# Five Pebbles Halo and room light

## Source evidence

- Local game artifact: Rain World `v1.11.8`, Steam Build `22785462`.
- `Assembly-CSharp.dll` SHA-256: `b6be1d4e18ce219d21091b51564cb6a11c1e4106b41de903eb8e58849cb16fdb`.
- REA decompilation: `Docs/arm-evidence/OracleGraphics.cs.txt`, `OracleGraphics.Halo` and `OracleGraphics.DrawSprites`.
- The standard Five Pebbles branch creates two circle sprites, 20 connection meshes and 100 memory pixels split across rings of 10, 30 and 60. The 100 pixels pulse on the rings; the separate 20 cubic connection curves flash and fade. The Halo only draws while the Oracle is conscious.
- Halo radii use `(3 + ring + push - 0.5 * averageVoice) * expand * 10` game pixels. The circles pulse and rotate; bits fill, fade and blink. Connection points start 300–500 px from room center, are clamped toward the arm rectangle, and may briefly light along a cubic curve. `DrawSprites` passes `stuckAt`, `handle`, `center + direction * Radius(2)`, and `center + direction * 400` to `Custom.Bezier`; the native mesh therefore uses the room point and the 400 px radial point as its endpoints, with the Halo-radius point as a control point.
- `OracleGraphics` creates a separate non-environmental `LightSource` with `HSL(0.1, 1, 0.5)`, radius 400 px and alpha from `SSOracleBehavior.working` for standard Five Pebbles.

## Desktop implementation

- `Assets/Scripts/OracleHaloGraphics.cs` creates the ring and connection geometry behind the puppet, arm and cable. Its simulation advances at 40 Hz and interpolates between render frames. Connection firing, decay and the 20 samples follow the source update/draw structure. Each sampled row uses Rain World's four-vertex layout, with adjacent rows stitched into one continuous strip; isolated sample quads had produced a dashed appearance. The desktop curve begins at the Halo rim and remains a single cubic Bezier. Its remote endpoint is extended along the radial direction past the orthographic camera's viewport, while the room anchor still determines that direction and the saved random handle still bends the curve. This is a desktop adaptation of the source's fixed 400-pixel remote endpoint. A deterministic seed is available through `-previewArmSeed` for capture comparisons.
- `Assets/ShadersAdditiveGlow.shader` provides the additive vertex-color pass. `PuppetHeadGraphics` creates the Halo child after the head sprite stack is ready.
- The source color is represented as `(1, 0.6, 0)`. The broad warm desktop radial overlay was removed; the 400 px source `LightSource` remains documented but is not drawn in this transparent-window pass.

## Continuous viewport curve pass

- REA Evidence `ev_d59f7de3f85d0e7bbc7dbe83b81862bf976f07a97c8d9ee7fcfbc4ca30a4f5da` observed the installed `Assembly-CSharp.dll` digest and MVID for `v1.11.8`. The requested nested type selectors were unmatched in that REA query, so the Halo draw body below is grounded in the retained decompilation excerpt, not claimed as a fresh REA method result.
- In `Docs/arm-evidence/OracleGraphics.cs.txt`, `OracleGraphics.Halo.DrawSprites` samples `Custom.Bezier` at `m / 19f` and writes four vertices per sample into the 20-row `TriangleMesh`. Each row extends 30% of the previous span backward; mesh topology joins consecutive rows. The source remote endpoint is `center + direction * 400f`.
- The desktop pass keeps 20 samples and the same single cubic curve through each rendered frame. It computes the orthographic viewport intersection from the current interpolated Halo center and the room-anchor radial direction, then extends the endpoint by 12% of the larger camera half-extent. The anchor therefore continues to determine the ray direction while the rendered curve reaches beyond the visible edge.
- Verification capture: `Builds/OracleHalo-20261129/CaptureContinuousViewportFinal/frame-0000.png` through `frame-0051.png`, plus `capture.png` and `motion-contact-sheet.jpg`. A deterministic capture seed was used. The sequence shows randomly firing pulses from the Halo rim, continuous sampled strokes, and pulses reaching beyond the viewport. The installed build was also captured at the settled side pose in `Builds/OracleHalo-20261129/CaptureContinuousViewportSide/`, including `motion-contact-sheet.jpg`. These captures verify two poses; live mouse-drag motion was not exercised in this pass. The curve center is recomputed from the interpolated puppet pose during `LateUpdate`.
- Installed-player captures: `Builds/OracleHalo-20261129/ReleaseCheckContinuousViewport/capture.png` and `Builds/OracleHalo-20261129/ReleaseCheckContinuousViewportSide/capture.png`; both player processes exited with code 0.
- Build log: `Builds/OracleHalo-20261129/BuildPulseContinuousViewport.log`. The candidate Windows player was built in `Builds/OracleHalo-20261129/Player/` before replacing `Iterator_Build/`.

## 2026-12-03 center and scale pass

- Source distinction: Rain World v1.11.8 `OracleGraphics.Halo.Center` returns
  the head position plus 20 game pixels along the body-to-head direction.
  `Builds/ArmSocket-20261129/source-halo-t060.png` is a Five Pebbles visual
  reference, but its capture build and exact frame time are unverified. Its
  visible ring center is offset from the pink head, consistent with that code.
  The desktop user specifically requested a head-centered circle, so this pass
  places the ring on the head; that center is a requested adaptation rather
  than the exact v1.11.8 source equation.
- The desktop Halo previously used `detailScale = 1.35` while the current head
  scene serializes `detailScale = 1`. The Halo now reads the head graphics'
  pixels-per-unit and detail scale before initializing, so its ring-to-head
  proportion follows the source's shared pixel scale. Radius pulsing and the
  source's 10-pixel-per-ring formula remain in place. At neutral expansion,
  outer memory bits have radius 55 source pixels against an 11.1-pixel head
  sprite width, a radius-to-head-width ratio of about 4.95. The previous
  mismatched desktop scales made that ratio about 6.68; the camera scales
  both together to the 2560×1440 desktop output.
- The render center now uses the current animated head position on every frame;
  ring pulse values still interpolate. The saved `OrbitCenter` used by the room
  pearl controller follows the same head-centered point.
- Windows transparent-player captures: baseline and candidate static views in
  `Builds/VisualPass-20261203/BaselinePlayer/` and `CandidateFinal/`, plus
  `MoveSequence/` (static to side to settled) and `DragRelease/` (held drag and
  release). The latter two CSVs record head and Halo centers with zero
  separation on every sampled frame, while the arm socket remains attached.
  Compilation and player build results are in
  `Builds/VisualPass-20261203/Build-Final.log`.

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
