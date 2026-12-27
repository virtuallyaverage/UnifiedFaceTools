# Unified Face Tools

Tools for face tracking blendshapes on VRChat avatars.

**Early development.** There is no inspector yet, and the package is not tested in a real upload.

## What it does now

VRChat's native face tracking (Avatars SDK 3.10.6 and later) has 102 tracking keys. An avatar with ARKit blendshapes has one blendshape where some of those keys need two or four: `cheekPuff` for both cheeks, `mouthFunnel` for both lips. This package makes the separate blendshapes (`CheekPuffLeft`, `CheekPuffRight`, `LipFunnelUpperLeft`, ...) from the ones the avatar has.

- The avatar in the scene, its model and its meshes are not changed. The new blendshapes are on a copy of the mesh that is put on the copy of the avatar that is built.
- The new blendshapes have the names of the tracking keys. A face tracking setup that matches blendshapes by name at build time, such as Pawlygon VRC Facetracking 2.x, uses them with no more work.

## How to use it

1. Add an empty object inside the avatar.
2. Add the component **Unified Face Tools > ARKit to Unified Expressions** to it.
3. Build or upload the avatar as usual.

`Tools > Unified Face Tools > Log Conversion Plan` writes to the Console what each tracking key gets.

The menu of the component (the three dots in its header) has **Copy Profile**, **Paste Profile**, **Export Profile** and **Import Profile**, to move the settings to another project.

The source repository has the documentation.
