# ARKit → Unified Expressions: differences and coverage map

Reference for the conversion. It shows what each standard has, what each shape affects, and which Unified Expressions shapes an ARKit avatar can and cannot supply.

**Sources** (read 2026-12-26):

- VRCFaceTracking source, commit `d5da2e3` — `VRCFaceTracking.Core/Params/Expressions/UnifiedExpressions.cs`, `UnifiedSimpleExpressions.cs`, `UnifiedExpressionsParameters.cs`
- VRCFT docs, v5.0 — [Unified Expressions](https://docs.vrcft.io/docs/tutorial-avatars/tutorial-avatars-extras/unified-blendshapes) and [ARKit compatibility](https://docs.vrcft.io/docs/tutorial-avatars/tutorial-avatars-extras/compatibility/arkit)
- The 52 ARKit names are Apple's `ARFaceAnchor.BlendShapeLocation` set.
- VRChat docs — [Face Tracking](https://creators.vrchat.com/avatars/face-tracking/), [OSC Face Tracking](https://creators.vrchat.com/avatars/face-tracking/osc), [Release 3.10.6](https://creators.vrchat.com/releases/release-3-10-6/)
- VRChat Avatars SDK 3.10.7 — `Packages/com.vrchat.avatars/Editor/VRCSDK/SDK3A/Components3/FaceTrackingAutoFill.cs` (the alias table)
- [Pawlygon VRC Facetracking](https://github.com/PawlygonStudio/VRC-Facetracking) 2.4.1, commit `040ace6`

Statements marked **(inferred)** are not in those sources. They are conclusions from them and need a test on a real avatar.

## The two standards

| | ARKit | Unified Expressions |
| --- | --- | --- |
| Other names | PerfectSync, AR52 | UE, "v2" parameters |
| Shape count | 52 | 102 base shapes in the docs. 88 are in the `UnifiedExpressions` enum; the other 14 (eye gaze, eyelid closed, pupil) are carried as eye data. |
| Naming | camelCase, `mouthSmileLeft` | PascalCase, `MouthSmileLeft` |
| Left/right | Many shapes are one shape for both sides: `cheekPuff`, `browInnerUp`, `mouthFunnel`, `mouthPucker`, `mouthRollUpper`, `mouthRollLower` | Almost every shape has a `Right` and a `Left`. The only centre shapes are the jaw, `MouthClosed`, `MouthRaiserUpper/Lower`, and most of the tongue. |
| Upper/lower lip | One shape for the whole mouth: `mouthFunnel`, `mouthPucker`, `mouthLeft`, `mouthRight` | Upper and lower lip are separate: `LipFunnelUpperRight`, `MouthLowerLeft`, … |
| Basis | Whole expressions | Single muscles. One ARKit shape can be two Unified shapes: `mouthSmileLeft` is `MouthCornerPullLeft` + `MouthCornerSlantLeft`. |
| Reach | Eyes, brows, cheeks, jaw, lips, tongue out | Adds pupils, nostrils, cheek suck, jaw clench/backward, full tongue, throat and neck |

### Unified Expressions has three layers

This matters for what the tool has to produce.

1. **Base shapes** — the 102 shapes. Tracking hardware fills these in.
2. **Blended shapes** — simpler shapes made from base shapes, for example `CheekPuff` = `CheekPuffRight` + `CheekPuffLeft`. The docs define 42 of them. ARKit shapes that are not a base shape are always one of these.
3. **Delivery** — how the values get to the blendshapes. There are two ways:
   - **Native (the target of this project).** VRChat takes the 102 base shapes as *tracking keys* and maps each one to a blendshape in the Avatar Descriptor. See the next section.
   - **Legacy OSC.** VRCFaceTracking sends avatar parameters: `v2/<name>` for every base shape, plus averaged ones (`v2/LipFunnel`) and two-direction ones (`v2/JawX` = `JawRight` − `JawLeft`). An animator turns them into blendshapes. These use synced parameter bits.

An avatar does not need a blendshape for every base shape. A blended shape on the mesh is a valid result in both ways of delivery.

## Output target: VRChat native face tracking

Avatars SDK 3.10.6 (released 2026-10-30) added a **Face Tracking** section to the Avatar Descriptor. Pawlygon VRC Facetracking 2.x fills that section in at build time. This is the output the tool must produce.

### The output is a mapping, not a set of names

- **Tracking keys.** VRChat has 102 keys. They are the 102 Unified Expressions base shapes with the same names. There are no keys for blended shapes.
- **Blendshapes Set.** A set has one row for each key: a blendshape name and a multiplier (1 = original strength). The blendshape can have any name.
- **Face Tracking Meshes.** Up to 16 meshes. A row applies to each mesh in the list that has a blendshape with that exact name.
- **More than one key can drive one blendshape.** The highest value wins. Values are not added. Example: `CheekPuffRight` and `CheekPuffLeft` both mapped to `cheekPuff`.
- **One key drives one blendshape in a set.** A second blendshape for the same key needs a second set or a Parameter Behavior.
- **Parameter Behaviors** compute a value from keys (`Max`, `Min`, `Add`, `Multiply`, or a custom expression such as `clamp(JawOpen * 2, 0, 1)`) and apply it to a blendshape, a blendshape limit, a set weight, or an animator parameter. Custom expressions have a budget: 256 instructions each, 2048 for the avatar.
- **Sync.** Face tracking values go to other players without use of the synced parameter budget. The sync is lossy.
- **Cost.** Each mapping counts once for each mesh that has the target blendshape. The count goes into the Performance Rank.

So a rename of ARKit shapes to Unified names is never necessary. What matters is which blendshape each key points to, and whether a blendshape exists that moves only what that key means.

### Names that are matched automatically

The SDK's **Auto-Fill Blendshapes** finds a blendshape for each key. Pawlygon calls the same function. The order is:

1. The key's own name, exact case: `CheekPuffRight`.
2. Other names for the same shape, any case: ARKit (`eyeBlinkRight`, `mouthClose`), SRanipal (`Cheek_Puff_Right`), Meta (`CHEEK_PUFF_R`).
3. Blended names that contain the key, any case: `CheekPuff`, `LipFunnelUpper`, `LipFunnel`, `MouthSmileRight`, `BrowDownRight`, `MouthRight`, …

ARKit names are found in step 2 or step 3, because most of them are a Unified name in another case (`cheekPuff` = `CheekPuff`).

Pawlygon adds one rule: a blendshape with a Unified name always wins over one with an ARKit name. If `CheekPuffRight` exists, `cheekPuff` is not used for either side.

**A generated blendshape with the exact key name is found first by the SDK and by Pawlygon.** This is the simplest way for the tool to supply its results.

### What a complete ARKit avatar gets with no tool

Result of the 3.10.7 alias table applied to the 52 ARKit names:

| | Count |
| --- | --- |
| Keys mapped | 66 of 102 |
| ARKit shapes used | 51 of 52 |
| ARKit shapes with more than one key | 11 |
| ARKit shapes not matched | 1: `browInnerUp` |

- **`browInnerUp` is not matched.** The alias table has `BrowUp`, `BrowUpRight` and `BrowUpLeft`, but not `BrowInnerUp`. `BrowInnerUpRight` and `BrowInnerUpLeft` stay empty until a person maps them by hand.
- **Split shapes work, but as one.** Both sides point to the same blendshape and the highest value wins. One raised cheek puffs both cheeks.
- **Shared shapes work.** `browDownRight` gets the higher of `BrowLowererRight` and `BrowPinchRight`.

### What is left for this tool

| Gap | What the tool adds |
| --- | --- |
| Split shapes move both sides | Real `…Right` and `…Left` blendshapes cut from the one source |
| `browInnerUp` is not matched | The mapping, and the left/right cut |
| 34 keys have no ARKit source | Sources from other blendshapes on the avatar (rule 1) |
| Incomplete ARKit sets | Stand-ins from visemes, MMD shapes, combined shapes |
| Shapes that are too strong or too weak | Multipliers as overrides |

## Coverage categories

| Category | Meaning | Unified base shapes | ARKit shapes used |
| --- | --- | --- | --- |
| **Direct** | Same meaning. Use the ARKit shape as it is. | 40 | 40 |
| **Split** | ARKit has one shape where Unified has two or four. The shape must be cut along the face centre line, between the lips, or both. | 20 | 8 |
| **Shared** | ARKit has one shape for two Unified shapes that move the *same* area. A cut cannot separate them. | 8 | 4 |
| **None** | ARKit has no source. | 34 | — |
| | **Total** | **102** | **52** |

A complete ARKit avatar gives 60 of 102 base shapes with no loss of meaning (Direct + Split) and 8 more as an approximation (Shared). All 52 ARKit shapes are used.

**No avatar is guaranteed to be complete.** Every row below is "if the ARKit shape exists".

## Map by face region

### Eyes

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `EyeLookOutRight/Left` | Eye looks out | `eyeLookOutRight/Left` | Direct |
| `EyeLookInRight/Left` | Eye looks in | `eyeLookInRight/Left` | Direct |
| `EyeLookUpRight/Left` | Eye looks up | `eyeLookUpRight/Left` | Direct |
| `EyeLookDownRight/Left` | Eye looks down | `eyeLookDownRight/Left` | Direct |
| `EyeClosedRight/Left` | Closes the eyelid | `eyeBlinkRight/Left` | Direct |
| `EyeSquintRight/Left` | Squeezes the eye socket muscles, lower lid tightens | `eyeSquintRight/Left` | Direct |
| `EyeWideRight/Left` | Eyelid opens beyond relaxed | `eyeWideRight/Left` | Direct |
| `EyeDilationRight/Left` | Pupil gets larger | — | None |
| `EyeConstrictRight/Left` | Pupil gets smaller | — | None |

Gaze, eyelid closed and pupil size are not in the `UnifiedExpressions` enum. VRCFaceTracking sends them as eye data (`v2/EyeLeftX`, `v2/EyeClosedLeft`, `v2/PupilDiameterLeft`, …).

### Brows

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `BrowLowererRight/Left` | Outer brow pulls down | `browDownRight/Left` | Shared |
| `BrowPinchRight/Left` | Inner brow pulls in and slightly down | `browDownRight/Left` | Shared |
| `BrowInnerUpRight/Left` | Inner brow pulls up | `browInnerUp` | Split left/right |
| `BrowOuterUpRight/Left` | Outer brow pulls up | `browOuterUpRight/Left` | Direct |

`browDownRight` is the blended shape `BrowDownRight`. VRCFaceTracking computes it as 0.75 × Lowerer + 0.25 × Pinch.

`browInnerUp` is the only ARKit shape that SDK 3.10.7 Auto-Fill does not match.

### Nose

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `NoseSneerRight/Left` | Side of the face pulls up into a sneer | `noseSneerRight/Left` | Direct |
| `NasalDilationRight/Left` | Nostril opens | — | None |
| `NasalConstrictRight/Left` | Nostril closes | — | None |

### Cheeks

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `CheekSquintRight/Left` | Cheek rises | `cheekSquintRight/Left` | Direct |
| `CheekPuffRight/Left` | Cheek puffs out | `cheekPuff` | Split left/right |
| `CheekSuckRight/Left` | Cheek sucks in | — | None |

### Jaw

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `JawOpen` | Jaw opens | `jawOpen` | Direct |
| `MouthClosed` | Closes the lips while the jaw is open. Works against `JawOpen`. | `mouthClose` | Direct |
| `JawRight`, `JawLeft` | Jaw moves sideways | `jawRight`, `jawLeft` | Direct |
| `JawForward` | Jaw moves forward | `jawForward` | Direct |
| `JawBackward` | Jaw pulls back | — | None |
| `JawClench` | Jaw muscles flex | — | None |
| `JawMandibleRaise` | Jawbone rises | — | None |

### Lips

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `LipSuckUpperRight/Left` | Upper lip tucks into the mouth | `mouthRollUpper` | Split left/right |
| `LipSuckLowerRight/Left` | Lower lip tucks into the mouth | `mouthRollLower` | Split left/right |
| `LipSuckCornerRight/Left` | Lip corner folds into the mouth | — | None |
| `LipFunnelUpperRight/Left`, `LipFunnelLowerRight/Left` | Lips push out into an open funnel | `mouthFunnel` | Split left/right and upper/lower |
| `LipPuckerUpperRight/Left`, `LipPuckerLowerRight/Left` | Lips pinch together and push out | `mouthPucker` | Split left/right and upper/lower |

### Mouth

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `MouthUpperUpRight/Left` | Upper lip pulls up | `mouthUpperUpRight/Left` | Direct |
| `MouthLowerDownRight/Left` | Lower lip pulls down | `mouthLowerDownRight/Left` | Direct |
| `MouthUpperDeepenRight/Left` | Outer upper lip pulls up, back and out | — | None |
| `MouthUpperRight/Left`, `MouthLowerRight/Left` | Upper or lower lip moves sideways | `mouthRight`, `mouthLeft` | Split upper/lower |
| `MouthCornerPullRight/Left` | Lip corner pulls strongly up and out | `mouthSmileRight/Left` | Shared |
| `MouthCornerSlantRight/Left` | Lip corner pulls slightly up | `mouthSmileRight/Left` | Shared |
| `MouthFrownRight/Left` | Lip corner pulls down | `mouthFrownRight/Left` | Direct |
| `MouthStretchRight/Left` | Lips stretch sideways and get thinner | `mouthStretchRight/Left` | Direct |
| `MouthDimpleRight/Left` | Lip corner pushes back into the face | `mouthDimpleRight/Left` | Direct |
| `MouthRaiserUpper` | Upper mouth rises, follows `MouthRaiserLower` | `mouthShrugUpper` | Direct |
| `MouthRaiserLower` | Lower mouth and chin push up | `mouthShrugLower` | Direct |
| `MouthPressRight/Left` | Lips press together and flatten | `mouthPressRight/Left` | Direct |
| `MouthTightenerRight/Left` | Lips squeeze together sideways and get thicker | — | None |

`mouthSmileRight` is the blended shape `MouthSmileRight`. VRCFaceTracking computes it as 0.8 × CornerPull + 0.2 × CornerSlant.

`mouthLeft` and `mouthRight` are not in the VRCFT comparison table. The VRChat SDK alias table confirms the mapping: `MouthRight` is an alias of `MouthUpperRight` and `MouthLowerRight`.

### Tongue

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `TongueOut` | Tongue comes out of the mouth | `tongueOut` | Direct |
| `TongueUp/Down/Right/Left` | Tongue points in a direction | — | None |
| `TongueRoll` | Sides of the tongue roll up | — | None |
| `TongueBendDown`, `TongueCurlUp` | Tongue tip arches down or up | — | None |
| `TongueSquish`, `TongueFlat` | Tongue gets narrow and thick, or wide and thin | — | None |
| `TongueTwistRight/Left` | Tongue tip rotates | — | None |

### Throat and neck

| Unified | What it does | ARKit source | Category |
| --- | --- | --- | --- |
| `SoftPalateClose` | Back of the throat closes | — | None |
| `ThroatSwallow` | Adam's apple moves up | — | None |
| `NeckFlexRight/Left` | Side of the neck flexes | — | None |

The VRCFT docs mark all four as unused by all tracking interfaces.

## What each category means for the tool

### Direct (40)

One mapping row for each key. No change to the mesh. Auto-Fill does this already.

### Split (20)

With no tool, all the keys of a split shape point to the one source and the highest value wins. The shape works, but the sides cannot move alone.

The tool makes new blendshapes from one source by scaling each vertex's movement with a mask. It gives them the exact key names, so that Auto-Fill and Pawlygon use them in place of the source.

| ARKit source | Cut | Result |
| --- | --- | --- |
| `cheekPuff` | Left/right | `CheekPuffRight/Left` |
| `browInnerUp` | Left/right | `BrowInnerUpRight/Left` |
| `mouthRollUpper` | Left/right | `LipSuckUpperRight/Left` |
| `mouthRollLower` | Left/right | `LipSuckLowerRight/Left` |
| `mouthFunnel` | Left/right and upper/lower | `LipFunnel` × 4 |
| `mouthPucker` | Left/right and upper/lower | `LipPucker` × 4 |
| `mouthRight` | Upper/lower | `MouthUpperRight`, `MouthLowerRight` |
| `mouthLeft` | Upper/lower | `MouthUpperLeft`, `MouthLowerLeft` |

Known risks **(inferred)**:

- **Left/right needs a soft edge at the centre line.** A hard cut makes a visible step when only one side is active. The parts must add back to the source shape so that both sides together look the same as before.
- **Left/right needs the centre of the face.** That is not always X = 0 on the mesh. This is an override the user must be able to set.
- **Upper/lower is harder than left/right.** There is no plane between the lips. The lip corners belong to both lips, and on a closed mouth the lips touch. The tool needs another way to tell the lips apart: for example, which vertices `mouthUpperUpLeft` and `mouthLowerDownLeft` move, or a region the user paints.
- **Teeth, tongue and other meshes** can share a blendshape name with the face. Each mesh needs the same cut.

### Shared (8)

`browDown` and `mouthSmile` each hold two Unified shapes that move the same vertices. A mask cannot separate them. Options:

1. **Map both keys to the one blendshape (recommended).** The highest value wins. Nothing is invented, no blendshape is added, and Auto-Fill does this already.
2. **Weight the two keys with a Parameter Behavior**, for example `MouthCornerPullRight * 0.8 + MouthCornerSlantRight * 0.2`, to get the VRCFaceTracking blend. This uses the custom expression budget. How it combines with a set row on the same blendshape is not tested **(inferred)**.
3. **Use a better source if the avatar has one** (rule 1 in `CLAUDE.md`). A separate "angry brow" or "grin" shape can make the two components really different.

### None (34)

ARKit cannot supply these. The tool reports them as not covered. It does not fill them with a guess.

| Shapes | Count | Note |
| --- | --- | --- |
| Pupil: `EyeDilation`, `EyeConstrict` | 4 | Often a bone or a material on avatars, not a blendshape |
| Nostril: `NasalDilation`, `NasalConstrict` | 4 | |
| `CheekSuck` | 2 | |
| `JawBackward`, `JawClench`, `JawMandibleRaise` | 3 | |
| `LipSuckCorner` | 2 | |
| `MouthUpperDeepen` | 2 | |
| `MouthTightener` | 2 | |
| Tongue, all but `TongueOut` | 11 | Avatars often have tongue shapes or tongue bones outside the ARKit set |
| Throat and neck | 4 | Not tracked by any interface. Lowest priority. |

The VRCFT docs say that the absence of these shapes "does not affect tracking quality" for an ARKit avatar. The avatar loses reach, not correctness.

These are the main targets for rule 1: other blendshapes on the avatar that move the same area.

## How the tool supplies its results

Decided 2026-12-26, "for now". Change it if a test on a real avatar shows a problem.

### Build order (read from source, 2026-12-26)

| Tool | Callback order |
| --- | --- |
| Pawlygon: matches names, writes the descriptor | −11500 |
| NDMF and Modular Avatar | −11000 |
| VRCFury | −10000 |

- All NDMF phases, also `FirstChance`, are in the −11000 callback. An NDMF plugin cannot run before Pawlygon. Only a plain `IVRCSDKPreprocessAvatarCallback` with an order below −11500 can.
- Pawlygon ignores a key override that names a blendshape which is not on the mesh at that moment.

### The decision

1. **Results are generated blendshapes with the exact key names.** Splits, `browInnerUp`, and stand-ins all go through this one channel. Pawlygon matches names on the build copy, so it finds them, and there is no dependency on Pawlygon's code. The SDK's Auto-Fill does not find them: it is a button in the editor that reads the mesh in the scene, and VRChat does not bind a blendshape to a key by name at runtime.
2. **The mesh is generated at edit time and cached.** The tool makes it when the settings change and keeps it as an asset, keyed on the source mesh and the settings. The same cached mesh is the data for the Edit mode display.
3. **The build only swaps the mesh.** A plain preprocess callback with an order below −11500 puts the cached mesh on the build copy. The avatar in the scene does not change.
4. **A mapping patch comes later.** It is necessary for an avatar with no Pawlygon component, because nothing else points the descriptor rows at the generated blendshapes. It is also the way to set multipliers and to make an alias with no copied blendshape. With a Pawlygon component: add key overrides on the build copy. With no Pawlygon component: change the rows of the descriptor on the build copy. The tool never owns the full descriptor setup.

### Known costs of this decision

- Pawlygon's inspector reads the mesh in the scene. It shows `cheekPuff` where the build uses `CheekPuffRight`. The display of this tool must show the true result.
- An alias with no change to the shape costs a copied blendshape until step 4 exists.
- The source blendshapes usually stay on the mesh for other animations, so mesh data increases by about the size of the split sources.
- In Play mode, build callbacks run only when VRCFury's play mode, NDMF's apply-on-play, or Av3Emulator starts them. The Run mode display can need its own trigger.
- The SDK's checks before upload read the avatar in the scene. A descriptor row that names a generated blendshape is reported as not resolved. The Kx generator's docs say that this warning does not stop the upload.

### What is built

State on 2026-12-27. All of it compiles in Unity 2022.3.22f1 with SDK 3.10.7. `Core/` has 46 tests and `Editor/` has 56, on made-up meshes. It was also run on one real avatar (a complete ARKit set, 30,042 vertices, 138 blendshapes): the cuts were checked in rendered pictures, and the SDK's build steps were run on it together with Pawlygon 2.4.1 and VRCFury 1.1564. Nothing is tested in a real upload or with a tracker.

- **Plan** (`Core/ConversionPlanner.cs`). From the blendshape names of a mesh, each of the 102 keys gets a status: `Existing`, `Direct`, `Shared`, `Generated`, `Combined`, `MissingSource`, `NoSource` or `Skipped`. A problem has a severity and a message.
- **Overrides.** For each key: another source blendshape, a multiplier, or off. Also: the meshes, the two splits on or off, the blend width, the centre line, the left direction, and the lip reference blendshapes.
- **Left/right cut** (`Core/SplitMasks.cs`). A smooth step across the centre line. Evidence, best first: values set by hand; left/right pairs of blendshapes on the mesh (where each one moves vertices, with no axis assumed and the names alone not trusted); the avatar's own left and right, which is X of the avatar root with the centre at 0. The last one needs no blendshape of any name. On the real avatar it differs from the pairs by 0.0 to 0.3% of the movement.
- **Upper/lower cut.** Evidence, best first. (1) A blendshape for each lip (`mouthUpperUp`, `mouthLowerDown`, or any that are set by hand): a vertex that they move gets its lip from how far each one moves it, and a vertex that they do not move gets its lip from its position along the direction between the two. (2) One blendshape that opens the mouth: what goes down in it is the lower side. It comes from a list set by hand, or the `aa` viseme of the avatar descriptor, or a blendshape named `jawOpen`. This is rougher: the mouth corners go with the lower lip. On the real avatar, 16 to 43% of the movement of a source is on the other lip against (1); the pictures show no tear, and the plan says when (2) is in use. (3) Neither: the keys use the source as one, with a warning.
- **Positions on the avatar** (`Editor/MeshGeometry.cs`). All positions and directions are measured from the avatar root, in the rest pose of the bones, and not in the mesh's own axes (the real avatar's mesh has Z up). They are made from the local position, rotation and scale of the objects between a bone and the root, so they are exactly the same wherever the avatar is in the scene. The blend width and the centre line are in metres at the avatar's own scale.
- **Mesh** (`Editor/MeshConversion.cs`). A copy of the mesh with the new blendshapes at the end. The blendshapes of the source keep their indexes.
- **Mesh swap.** Tests (`Tests/Editor/MeshSwapTests.cs`) show that the swap keeps, with no extra code: the blendshape weights set on the renderer, the renderer's bounds, bones, root bone and materials, and the vertex order, triangles, bind poses and bone weights of the mesh. A source blendshape has the same index and the same movement after the swap. A mesh with Read/Write off is converted in the editor.
- **Cache** (`Editor/GeneratedMeshStore.cs`). Assets in `Assets/UnifiedFaceTools/Generated`, keyed on the source mesh asset and the settings. For now the mesh is made at the first build, not at edit time.
- **Build hook** (`Editor/ConversionBuildHook.cs`). Order −12000. If it fails, the avatar is built with no generated blendshapes and the Console has the error.
- **Profile** (`Editor/ProfileIO.cs`). The settings as JSON text: copy, paste, export and import from the component's menu. See [profile-format.md](profile-format.md).
- **Mesh list by name** (`Editor/MeshTargets.cs`). The meshes to convert are saved as object names or paths, not as references. A name that the avatar does not have is reported.
- **Automatic mesh choice.** With no mesh list, each mesh that has ARKit blendshapes to cut is converted. A mesh whose left and right blendshapes do not move a left and a right side (a debug panel of a face tracking template) is left alone.
- **Report and pictures** (`Tests/Editor/AvatarReport.cs`, `AvatarRender.cs`). Development tools that run in batch mode on a scene: a text report of meshes, blendshapes, descriptor and plan, and contact sheets of the face with each generated blendshape. See `CLAUDE.md`.
- **Plan log.** `Tools > Unified Face Tools > Log Conversion Plan` writes the plan to the Console. It is a stand-in until the inspector exists.

- **Scene tools** (`Tests/Editor/SceneTool.cs`). Development tools: make a copy of a scene with an object of an avatar swapped for a prefab, and run the SDK's build steps on a copy of an avatar, also with the avatar moved. See `CLAUDE.md`.

Not built: the inspector, the Edit mode and Play mode displays, the mapping patch (step 4), and stand-ins from the reverse map.

### Measured

One real avatar, 2026-12-26 and 27. The files are in `Logs/face-renders/` on the machine where it was done.

- **Time to make the mesh:** 51 to 89 ms for 30,042 vertices, 138 source blendshapes and 20 new ones. A later build with no change loads the cached mesh.
- **Pawlygon finds the generated blendshapes by name.** After the build steps, 14 keys point to generated blendshapes in the blendshapes set (`CheekPuffRight -> 'CheekPuffRight'`), and Pawlygon's own expressions drive the other 6 (`BrowInnerUpLeft`, `BrowInnerUpRight` and the four `LipFunnel` blendshapes). All 20 are in use. 68 of 102 keys have a blendshape.
- **VRCFury's blendshape optimizer keeps them.** The mesh goes from 158 to 111 blendshapes and the 20 generated ones are still there.
- **Build steps with this tool, Pawlygon and VRCFury:** no errors, 7 to 12 s.
- **A moved avatar gives the same result.** With the avatar moved, turned, scaled and under a parent object: the same face tracking rows, exactly the same blendshape movement, no errors, and the same cache entry.

### Not measured yet

- A real upload, and the face with a tracker in VRChat.
- Old meshes in the cache folder are not removed. A change of settings or of the source mesh leaves the earlier mesh there.
- Avatar Optimizer. Only VRCFury's optimizer was run.
- An avatar with an incomplete ARKit set, or with no standard names. Those cases have tests on made-up meshes only.

## Open questions

- **Incomplete ARKit avatars.** See [reverse-map.md](reverse-map.md). It has its own open questions.
- **Eyes.** The descriptor's Eye Gaze Mode is `Bone Rotation`, `Face Tracking` (the `EyeLook*` rows), or `Both`. Eyelids use `EyeClosedRight/Left` when Eyelids Type is `Face Tracking`. Find out which mode ARKit avatars need: their `eyeLook*` shapes usually move the eyelids around the eye, not the eye.
- **Left and right.** The VRCFT table maps `Right` to `Right`. Do not trust the side in a blendshape name: compare the centre of the vertices that each blendshape of a pair moves, and swap the pair if the sides are opposite. The Kx generator does this. Left as seen from the avatar is X < 0 in mesh-local coordinates.
