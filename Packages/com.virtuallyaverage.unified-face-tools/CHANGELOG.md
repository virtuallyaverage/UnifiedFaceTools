# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the package uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- The component "ARKit to Unified Expressions". At build time it adds blendshapes with tracking key names to a copy of the mesh: a left and a right blendshape from `cheekPuff`, `browInnerUp`, `mouthRollUpper` and `mouthRollLower`; four from `mouthFunnel` and `mouthPucker`; an upper and a lower from `mouthLeft` and `mouthRight`. The avatar in the scene is not changed.
- Overrides for each tracking key (another source blendshape, a multiplier, or off), for the meshes, the centre line, the left direction, and the blendshapes that show where the lips are.
- Profiles: the settings as JSON text, to copy, paste, export and import.
- `Tools > Unified Face Tools > Log Conversion Plan`.

### Known limits

- No inspector. The settings are the plain fields of the component.
- Not tested in a real upload.
