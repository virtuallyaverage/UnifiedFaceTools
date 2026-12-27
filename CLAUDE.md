# Unified Face Tools

A Unity editor plugin for VRChat avatars. The end goal is to make it easy to get face tracking blendshapes onto an avatar and to modify them.

Repository layout, development setup and releasing are in [README.md](README.md). All plugin code goes in `Packages/com.virtuallyaverage.unified-face-tools/`.

## Current focus: ARKit → Unified Expressions

Take an avatar that already has ARKit blendshapes and produce the Unified Expressions set from it.

What makes this hard:

- **Most of the information is there, but not in the right form.** For example, ARKit has one `cheekPuff`, while Unified Expressions needs separate left and right shapes. There are other differences in the specifications like this one.
- **Every blendshape is optional.** Nothing is guaranteed to exist. Avatar authors make these shapes by hand, and many avatars have only a bare minimum such as a smile and jaw open/close.
- So the conversion must be careful: extract what the avatar has, and never assume a shape is present.

**Output target:** VRChat's native face tracking (Avatars SDK 3.10.6 and later). The Avatar Descriptor maps each of 102 tracking keys, which are the Unified Expressions base shapes, to a blendshape of any name. Prefabs such as Pawlygon VRC Facetracking fill that mapping in at build time. The SDK already matches ARKit names, so the work of this tool is what that match cannot do: real left/right shapes, shapes with no ARKit source, and incomplete avatars.

**How results are supplied (decided 2026-12-26, for now):** the tool generates blendshapes with the exact tracking key names, so Pawlygon finds them by name on the build copy. An avatar with no Pawlygon component needs a patch of the descriptor rows on the build copy, because the SDK's Auto-Fill is an editor button that reads the mesh in the scene. The mesh is generated at edit time and cached as an asset. At build, a plain SDK preprocess callback with an order below −11500 (before Pawlygon, NDMF and VRCFury) swaps the cached mesh onto the build copy. The tool does not own the descriptor's face tracking setup.

The shape-by-shape map of what ARKit can and cannot supply is in [Docs/arkit-to-unified-expressions.md](Docs/arkit-to-unified-expressions.md). Read it before working on the conversion, and update it when a mapping is confirmed or corrected.

The map for avatars with an incomplete ARKit set or none (stand-ins from visemes, MMD, VRoid and other blendshapes), and the list of other tools in this area, is in [Docs/reverse-map.md](Docs/reverse-map.md).

## Code layout

All code is in `Packages/com.virtuallyaverage.unified-face-tools/`.

| Folder | Assembly | Contents |
| --- | --- | --- |
| `Core/` | `UnifiedFaceTools.Core` | No Unity references. The tracking key list, the ARKit rules, the planner (names in, plan out) and the mask math for the cuts. |
| `Runtime/` | `UnifiedFaceTools.Runtime` | The settings component. It holds data only. |
| `Editor/` | `UnifiedFaceTools.Editor` | Reads and makes meshes, keeps the mesh cache, and runs the build hook. |

Keep decisions and math in `Core/`, because that is the only part with tests that run outside Unity:

```
cd Tests/Core.Tests && dotnet test
```

`Tests/Core/` compiles the `Core/` sources as .NET Standard 2.1 with C# 9, the same limits as Unity 2022.3, with warnings as errors.

`Runtime/` and `Editor/` have edit-mode tests in the package's `Tests/Editor/`. They need the Unity editor (2022.3.22f1), in batch mode:

```
<Unity> -batchmode -nographics -projectPath . -runTests -testPlatform EditMode \
  -assemblyNames UnifiedFaceTools.Editor.Tests -testResults /tmp/results.xml -logFile /tmp/unity.log
```

The exit code is 0 when all tests pass. Compile errors are in the log as `error CS`. Close the project in the Unity editor first: two editors cannot open one project. The tests use small made-up meshes, not a real avatar, so a result on a real avatar still needs a check by eye.

The VRChat packages in `Packages/` (`com.vrchat.*`) are restored from `Packages/vpm-manifest.json` and are not committed.

### See a result on a real avatar with no build

Two development tools in `Tests/Editor/` run in batch mode on a scene in `Assets/` (test avatars there are local only and never committed). They change and save nothing. Use them before you say that a change to the cuts works: numbers alone did not show the Z-up bug.

```
# Text report: meshes, blendshape names, descriptor face settings, the plan for each mesh, generation time
<Unity> -batchmode -nographics -projectPath . -quit -logFile /tmp/report.log \
  -executeMethod UnifiedFaceTools.Editor.Tests.AvatarReport.Run -reportScene "Assets/<scene>.unity" -reportOut /tmp/report.md

# Pictures: contact sheets of the face, zoomed on what each blendshape moves. No -nographics: it needs the GPU.
<Unity> -batchmode -projectPath . -quit -logFile /tmp/render.log \
  -executeMethod UnifiedFaceTools.Editor.Tests.AvatarRender.Run -renderScene "Assets/<scene>.unity" -renderAvatar "<avatar name>" -renderOut /tmp/render
```

Each row of a sheet is: neutral, the source blendshape, then each blendshape generated from it. The `.txt` file beside the sheets names the rows. The avatar's right side is on the left of a front picture.

Add `-renderNoNames` to the pictures command to make the cuts with only the evidence that needs no standard name. The report has a section that compares that evidence with the normal result in numbers.

```
# Run the SDK's build steps (this tool, then Pawlygon, NDMF, VRCFury if installed) on a copy of an avatar, as an upload does.
# -toolMove does it a second time with the avatar moved, turned, scaled and under a parent, and compares. The scene is not saved.
<Unity> -batchmode -projectPath . -quit -logFile /tmp/build.log \
  -executeMethod UnifiedFaceTools.Editor.Tests.SceneTool.BuildCheck -toolScene "Assets/<scene>.unity" -toolAvatar "<avatar name>" -toolOut /tmp/build.md -toolMove
```

The first run after Pawlygon is installed fails with "still setting up its temporary files package". Run it again.

## Project rules

### 1. Expand on the information that exists

Before treating a target shape as missing, look for blendshapes already on the avatar that move the same part of the face. Often one exists and can be used as a source, even when it is not the exact ARKit shape.

### 2. Never modify the base avatar

Non-destructive methods are the only option. The output is a set of patches applied on top of the avatar, in the same way VRCFury and Modular Avatar work. A user must never be at risk of ruining their version of the avatar: no edits to the original meshes, FBX, prefabs, or other source assets.

### 3. Debugging must be simple

The usual workflow for tools like this is a build of a minute or more, then turning on emulators, then checking by hand what changed. That is not acceptable here. The result of what the tool does must be visible directly and intuitively.

- Build a display for **Edit mode** and a display for **Play mode**.
- They can be separate implementations with different displays.

### 4. Exportable

People often have many projects with different versions of the same avatar. Moving work between those projects is an expected design requirement, not an extra. Design the data so that it is not tied to one project or one copy of the avatar.

The way to do this is the JSON profile: see [Docs/profile-format.md](Docs/profile-format.md). Every setting is saved by name (tracking key, blendshape, object name or path), never as a reference to an object or asset. A new setting must go into the profile and follow that rule.

### 5. Automatic, with overrides, warnings and errors

The tool does most of the boilerplate work on its own. But avatars always have quirks, so overrides are required. Examples: which mesh is the body/face mesh, blendshape multipliers.

When an override, or anything else, makes the result inoperable, flag it visually in the interface. Do not fail silently.

### 6. Keep the interface neat

An intuitive interface is going to be very difficult with Unity's menu layouts and UI systems. Use the `/frontend-design` skill when building or reshaping UI.

### 7. Do not depend on names or conventions

Only a few things are required by the VRChat SDK. Nothing else about an avatar is guaranteed to be there or to be standard: not a blendshape name, not a mesh named `Body`, not the axes or the scale of a mesh, not where the avatar is in the scene.

- A standard name (ARKit, Unified Expressions, a viseme) is a hint that saves the user work. It is never a requirement. Each thing that the tool finds by name must also be possible to give by hand, and must have a fallback that needs no name.
- Order of evidence: what the user set; what the avatar's own data says (the avatar descriptor, the bones); names; then geometry of the avatar itself.
- Measure on the avatar, from the avatar root (`Editor/MeshGeometry.cs`), not in a mesh's own axes and not in scene positions. Errors from a moved, turned, scaled or re-parented avatar are common in tools like this one.
- When the evidence is weak or absent, the result must degrade and say so in the plan. It must not fail, and it must not guess silently.
- A change to the cuts needs a test with no standard names and with a moved avatar (`Tests/Editor/VersatilityTests.cs`).
