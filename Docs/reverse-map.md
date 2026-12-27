# Reverse map: stand-in sources for missing shapes

[arkit-to-unified-expressions.md](arkit-to-unified-expressions.md) starts from a complete ARKit avatar. This page is for the usual case: the ARKit set is incomplete or absent. For each tracking key, it lists the other blendshapes that can supply it.

**Sources** (read 2026-12-26):

- [Kx VRC ARKit BlendShape Generator](https://github.com/limit7412/VRCARKitBlendShapeGenerator), commit `7cd5a8f`, MIT — `docs/mapping.en.md` and `Editor/Domain/ARKitMappingTable*.cs`. Its v2 table is the baseline here. Its author measured the results on seven avatars.
- VRChat Avatars SDK 3.10.7 — the descriptor fields and the alias table
- [Warudo 3D primer](https://docs.warudo.app/docs/tutorials/3d-primer) — the MMD and VRoid name lists

Nothing on this page is tested in this project. The **Basis** column shows where each row comes from:

| Basis | Meaning |
| --- | --- |
| K | Kx generator v2 table. Tested by its author, not by us. |
| D | Read from the Avatar Descriptor. No name match is necessary. |
| U | A proposal of this project. Not tested by anyone. |

## Prior art

Other tools are already in this area. Know them before more design work.

| Tool | What it does |
| --- | --- |
| Kx VRC ARKit BlendShape Generator | NDMF plugin. Generates ARKit or Unified Expressions blendshapes from VRChat and MMD blendshapes. Splits left/right by X and upper/lower by a detected lip boundary. Makes some mouth and tongue shapes by moving vertices. Can write a Blendshapes Set. Has an NDMF preview. |
| Kx VRC NativeFT Manager | Same author. Sets up native face tracking on the descriptor. |
| Modular Avatar | Has an `MA Native Facial Tracking` component that writes the descriptor's face tracking setup. |
| Pawlygon VRC Facetracking 2.x | Writes the descriptor's face tracking setup. See the other page. |
| FaceKeys | Blender add-on. Makes the keys on the model before export. |

The Kx generator runs in the NDMF `Transforming` phase, which is after Pawlygon has matched names (−11500). Its blendshapes are not seen by Pawlygon. The decision of this project (mesh swap below −11500) does not have that problem.

### The Kx generator against the project rules

From its docs and source (commit `7cd5a8f`). It was not run.

| Rule | Kx generator | Gap |
| --- | --- | --- |
| 1. Expand on existing information | Name tables for VRChat, MMD and English names. Per-side pairs. Custom mappings. | Does not use the descriptor's viseme and eyelid blendshapes as sources. No region mask for full-face expressions. For an existing ARKit avatar it splits `browInnerUp` and `cheekPuff` left/right and `mouthFunnel`, `mouthLeft`, `mouthRight` upper/lower. It does not split `mouthRollUpper`, `mouthRollLower`, `mouthFunnel` or `mouthPucker` left/right. |
| 2. Never modify the base avatar | Met. NDMF plugin, works on the build copy. | — |
| 3. Simple debugging, Edit and Play mode | Edit mode is strong: NDMF preview in the Scene view, a slider for each shape, and "Test Expressions" that move many keys together. | No Play mode display found. The preview does not match the build with some other fix tools. |
| 4. Exportable | Settings are on a component in the scene. | No export or import. One built-in preset. |
| 5. Automatic with overrides, warnings, errors | Automatic. Overrides for the mesh, strength, and each mapping. | One target mesh only. Five warnings or errors in the inspector code; none is for a key with no source. |
| 6. Neat interface | Not judged. One inspector with about 20 settings, in English and Japanese. | — |

Other points:

- It generates at each build in NDMF. No cache was found.
- It needs NDMF.
- Its README says the code is fully generated, is for the author's own use, and that maintenance must not be expected. The licence is MIT, so its mapping table and its measurements can be used here with credit.

## Where to look for a source

Use the first place that gives an answer.

1. **The Avatar Descriptor (D).** The avatar's author has already said which blendshapes these are:
   - Lip Sync: the 15 viseme blendshapes (`sil`, `pp`, `ff`, `th`, `dd`, `kk`, `ch`, `ss`, `nn`, `rr`, `aa`, `e`, `ih`, `oh`, `ou`) and their mesh.
   - Eye Look, Eyelids: the blendshapes for blink, looking up and looking down.
   - Eye Look, Eyes: the eye bones. With eye bones, gaze needs no blendshape (Eye Gaze Mode `Bone Rotation`).
2. **The SDK alias table.** ARKit, SRanipal, Meta and blended Unified names. See the other page.
3. **A pair of per-side blendshapes.** The same name with `L`/`R` or `Left`/`Right`.
4. **A both-sides blendshape with a known name.** VRChat (`vrc.blink`, `vrc.v_aa`), MMD (`まばたき`, `あ`), VRoid (`Fcl_EYE_Close`), and common English names (`mouth_smile`).
5. **Later, if the above is not enough:** the animation clips of the FX layer (a clip named "Smile" shows which blendshapes make a smile), and the area of the face that a blendshape moves.

### Name match rules (K)

- Ignore case and the separators `.`, `_`, `-` and space.
- Also try the name with no `1` at the end (`mouth_tongue1` = `mouth_tongue`).
- For a pair, the side suffix can be before or after a number (`mouth_smile_L`, `mouth_smile1_L`, `mouth_smile_L1`).
- **Do not trust the side in the name.** Compare the centre of the vertices that each blendshape of a pair moves. If the sides are opposite to the names, swap them.
- Left as seen from the avatar is X < 0 in mesh-local coordinates.
- Some VRoid models have the mesh name in front: `Face.M_F00_000_00_Fcl_MTH_A`.

## Operations

| Operation | Meaning |
| --- | --- |
| Alias | Use the source with no change |
| Scale | Multiply the movement by a weight |
| Split left/right | Cut along the face centre line |
| Split upper/lower | Cut between the lips |
| Invert | Use the opposite movement (weight −1) |
| Region mask | Keep only one area of a full-face expression. Not in the Kx tool. (U) |

## Rules from the Kx measurements

1. **One source goes to one key.** A tracker sends many keys at the same time, and copies of one source add up. With one source in two keys, a full smile closed the eyes to 0.83–0.97 of a blink, and all mouth keys together opened the mouth 1.9–2.8 times as far as `あ`.
2. **If a source must go to two keys, decrease the weights.** `あ` goes to `JawOpen` at 1.0 and to `MouthLowerDown` at 0.45. The test: all keys at half strength must stay within 1.02–1.18 times the source.
3. **`MouthClosed` is the inverse of the `JawOpen` source.** Then the two together give a closed mouth. A source such as `ん` does not close the mouth when the jaw is open.
4. **Do not make `LipPucker` from `う`.** It breaks the mouth shape. Use it only for `LipFunnel`, at 0.6.
5. **`BrowInnerUp` comes from `にこり`, not from `困る`.** On many avatars `困る` also lowers the outer end of the brow.
6. **For `BrowOuterUp`, use the both-sides shape before a pair.** On some avatars the per-side shapes are 1.3–2 times as large.
7. **Subtraction was tried and rejected** for the lips (vowel minus `あ`). The result moved too little.

One more rule follows from the VRChat docs: a viseme blendshape that is also a face tracking source moves twice when the user speaks. The descriptor's **Viseme Dampen** setting is the fix for this. It needs the Lip Sync mode `Viseme Blend Shape Face Tracking`.

## The map

Sources are in order of preference. A key with `Right/Left` and a both-sides source needs a left/right split.

### Eyes

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `EyeClosedRight/Left` | Pair: `vrc.blink_right/left`, `blink_right/left`, `Blink_R/L` | Alias | 1.0 | K |
| | Pair: `Fcl_EYE_Close_R/L`; MMD `ｳｨﾝｸ２右` (right) and `ウィンク２` (left) | Alias | 1.0 | U |
| | The descriptor's blink blendshape | Split left/right | 1.0 | D |
| | `vrc.blink`, `まばたき`, `blink` | Split left/right | 1.0 | K |
| `EyeLookUpRight/Left`, `EyeLookDownRight/Left` | The descriptor's looking up and looking down blendshapes | Split left/right | 1.0 | D, U |
| `EyeLookInRight/Left`, `EyeLookOutRight/Left` | None. Use the eye bones. | — | — | — |
| `EyeSquintRight/Left` | `lower_eyelid_up`, `eye_under_up`, `underlid_up`, `eye_cheek_up` | Split left/right | 1.0 | K |
| | `笑い` | Split left/right | 0.3 | K |
| `EyeWideRight/Left` | `びっくり`, `見開き`, `驚き` | Split left/right | 1.0 | K |
| `EyeConstrictRight/Left` | Pupil only: `eye_pupil_small`, `pupil_small`, `doukou_small`, `eye_pupil_size_small`. Then `瞳小`, `瞳孔小`, `瞳縮小` | Split left/right | 1.0 | K |
| `EyeDilationRight/Left` | Pupil only: `eye_pupil_big`, `pupil_big`, `doukou_big`, `eye_pupil_size_big`, `pupil_large`. Then `瞳大`, `瞳孔大`, `瞳拡大` | Split left/right | 1.0 | K |

MMD `ウィンク` and `ウィンク右` are winks with a smile in the eye. `ウィンク２` and `ｳｨﾝｸ２右` are plain winks, so they are the better source for a closed eye. `ｳｨﾝｸ２右` is written with half-width katakana.

### Brows

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `BrowLowererRight/Left` and `BrowPinchRight/Left` | `怒り`, `真面目` | Split left/right, both keys to the one shape | 1.0 | K |
| `BrowInnerUpRight/Left` | `にこり`, `eyebrow_smile`, `eyebrow_happy`, `brow_happy`, `brow_joy`, `eyebrow_joy` | Split left/right | 0.7 | K |
| `BrowOuterUpRight/Left` | `上`, `eyebrow_up`, `brow_up` | Split left/right | 1.0 | K |

### Nose and cheeks

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `NoseSneerRight/Left` | None. (The Kx v1 table used `怒り`. v2 removed it.) | — | — | K |
| `CheekSquintRight/Left` | `face_cheek_up`, `cheek_up` | Split left/right | 1.0 | K |
| `CheekPuffRight/Left` | `cheek_puku`, `face_cheek_puku`, `cheek_inflate`, `face_cheek_inflate`, `option_pout` | Split left/right | 1.0 | K |
| `CheekSuckRight/Left` | None | — | — | — |

### Jaw

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `JawOpen` | The descriptor's `aa` viseme | Alias | 1.0 | D |
| | `vrc.v_aa`, `あ` | Alias | 1.0 | K |
| `MouthClosed` | The source that `JawOpen` uses | Invert | −1.0 | K |
| `JawRight`, `JawLeft`, `JawForward` | None by name | — | — | — |

### Lips and mouth

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `LipFunnel` (4 keys) | The descriptor's `ou` viseme; `vrc.v_ou`, `う` | Split upper/lower | 0.6 | D, K |
| `LipPucker` (4 keys) | `mouth_narrow` | Alias, all keys to the one shape | 1.0 | K |
| | MMD `口横狭め` | Alias, all keys to the one shape | 1.0 | U |
| `LipSuck` (6 keys) | None | — | — | — |
| `MouthCornerPullRight/Left` and `MouthCornerSlantRight/Left` | Pair: `Smile_R/L`, `mouth_smile_R/L` | Alias, both keys to the one shape | 1.0 | K |
| | `口角上げ`, `mouth_corner_up`, `mouth_smile` | Split left/right | 1.0 | K |
| `MouthFrownRight/Left` | `口角下げ`, `mouth_corner_down` | Split left/right | 1.0 | K |
| `MouthStretchRight/Left` | `口角広げ`, `口横広げ`, `mouth_wide` | Split left/right | 1.0 | K |
| `MouthUpperUpRight/Left` | The descriptor's `ih` viseme; `vrc.v_ih`, `い` | Split left/right | 0.75 | D, K |
| `MouthLowerDownRight/Left` | The descriptor's `aa` viseme; `vrc.v_aa`, `あ` | Split left/right | 0.45 | D, K |
| `MouthUpperRight/Left`, `MouthLowerRight/Left` | None by name | — | — | — |
| `MouthRaiserUpper/Lower`, `MouthPress`, `MouthDimple`, `MouthTightener`, `MouthUpperDeepen` | None by name | — | — | — |

The Kx v2 table removed these smile and frown sources that v1 had: `にやり`, `∧`, `にっこり` for the smile, and `への字`, `悲しみ` for the frown.

### Tongue

| Key | Stand-in sources | Operation | Weight | Basis |
| --- | --- | --- | --- | --- |
| `TongueOut` | `mouth_tongue`, `tongue_front`, `tongue_out`, `ぺろっ` | Alias | 1.0 | K |
| All other tongue keys | None by name | — | — | — |

### VRoid names

VRoid models use `Fcl_` names. The Kx table does not have them. These are proposals, by the meaning of the name only.

| Key | VRoid source | Operation | Basis |
| --- | --- | --- | --- |
| `EyeClosedRight/Left` | `Fcl_EYE_Close_R/L`, then `Fcl_EYE_Close` | Alias, or split left/right | U |
| `EyeWideRight/Left` | `Fcl_EYE_Surprised`, `Fcl_EYE_Spread` | Split left/right | U |
| `EyeSquintRight/Left` | `Fcl_EYE_Joy_R/L`, then `Fcl_EYE_Joy`, at 0.3 | Scale | U |
| `BrowLowerer` and `BrowPinch` | `Fcl_BRW_Angry` | Split left/right | U |
| `BrowInnerUpRight/Left` | `Fcl_BRW_Joy`, `Fcl_BRW_Fun` | Split left/right | U |
| `BrowOuterUpRight/Left` | `Fcl_BRW_Surprised` | Split left/right | U |
| `JawOpen` | `Fcl_MTH_A` | Alias | U |
| `LipFunnel` | `Fcl_MTH_U` at 0.6 | Split upper/lower | U |
| `MouthUpperUpRight/Left` | `Fcl_MTH_I` at 0.75 | Split left/right | U |
| `MouthCornerPull` and `MouthCornerSlant` | `Fcl_MTH_Fun` | Split left/right | U |

The `Fcl_ALL_*` shapes move the full face. They are sources only with a region mask.

## Keys with no stand-in by name

These have no source in a usual avatar. The tool reports them as not covered.

| Keys | Note |
| --- | --- |
| `EyeLookIn`, `EyeLookOut` | Not necessary with eye bones |
| `NoseSneer`, `NasalDilation`, `NasalConstrict` | |
| `CheekSuck` | |
| `JawRight`, `JawLeft`, `JawForward`, `JawBackward`, `JawClench`, `JawMandibleRaise` | The Kx tool makes the first four by moving vertices. Off by default there. |
| `LipSuck` (6 keys) | The Kx tool makes the corner pair by moving vertices |
| `MouthUpperRight/Left`, `MouthLowerRight/Left`, `MouthRaiser`, `MouthPress`, `MouthDimple`, `MouthTightener`, `MouthUpperDeepen` | The Kx tool makes some of these by moving vertices |
| Tongue, all but `TongueOut` | The Kx tool makes them from the `TongueOut` shape |
| Throat and neck | Not tracked by any interface |

Shapes made by moving vertices, with no source blendshape, are a different method from a stand-in. This project has not decided to do that.

## What a bare-minimum avatar gets

An avatar with only visemes and a blink, set up in the descriptor:

| Key | Source |
| --- | --- |
| `EyeClosedRight/Left` | Blink, split |
| `JawOpen` | `aa` |
| `MouthClosed` | `aa`, inverted |
| `MouthLowerDownRight/Left` | `aa` at 0.45, split |
| `MouthUpperUpRight/Left` | `ih` at 0.75, split |
| `LipFunnel` (4 keys) | `ou` at 0.6, split |

That is 12 of 102 keys, plus gaze from the eye bones. With looking up and looking down blendshapes in the descriptor, 4 more.

## Open questions

- **Test the K rows on real avatars.** The weights are from another tool's measurements on seven avatars.
- **Test the U rows**, the VRoid table most of all.
- **Region mask.** Many avatars have full-face expression shapes for gestures ("Smile", "Angry"). A mask can take the mouth or the brows out of them. This is rule 1 of the project, and no tool found does it. It needs a way to know the face areas.
- **Stand-ins from visemes and Viseme Dampen.** Find out if the tool must set or recommend Viseme Dampen when `JawOpen` comes from `aa`.
- **Shapes from moved vertices.** Decide if this project does that, or leaves it to the Kx tool.
