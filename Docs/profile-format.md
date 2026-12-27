# Profile format

A profile is the settings of one converter as JSON text. It is how work moves between projects and between versions of an avatar (rule 4 in `CLAUDE.md`).

Code: `Runtime/ConverterProfile.cs` (the fields), `Editor/ProfileIO.cs` (read, write, checks), `Editor/ProfileMenu.cs` (the commands).

## How to use it

The commands are in the menu of the **ARKit to Unified Expressions** component (the three dots in its header). They move to the inspector when it exists.

| Command | Use |
| --- | --- |
| Copy Profile | Puts the text on the clipboard |
| Paste Profile | Reads the text from the clipboard. Works between two open projects. |
| Export Profile… | Writes a `.json` file |
| Import Profile… | Reads a `.json` file |

An import replaces all the settings of the converter. It does not add to them. One undo step puts the earlier settings back.

## Example

```json
{
    "type": "UnifiedFaceTools.ConverterProfile",
    "format": 1,
    "tool": "0.0.1",
    "label": "My avatar",
    "meshes": ["Body"],
    "splitSides": true,
    "splitLips": true,
    "blendWidth": 0.005,
    "leftDirection": "Automatic",
    "overrideCenter": false,
    "centerX": 0.0,
    "upperLipReferences": [],
    "lowerLipReferences": [],
    "mouthOpenReferences": [],
    "overrides": [
        { "key": "CheekSuckLeft", "source": "cheek_suck", "splitSide": true, "skip": false, "multiplier": 0.8 }
    ]
}
```

## Fields

| Field | Meaning |
| --- | --- |
| `type` | Always `UnifiedFaceTools.ConverterProfile`. Text with another value is not a profile. |
| `format` | The format number. This version of the tool writes 1. |
| `tool` | The version of the tool that wrote the text. For messages only. |
| `label` | A name for the person who reads the file. The export uses the avatar's name. The tool does not use it. |
| `meshes` | The meshes to convert. Each entry is the name of an object (`Body`) or its path from the avatar root (`Armature/Head/Face`). Empty = automatic. |
| `splitSides`, `splitLips` | The left/right cut and the upper/lower cut, on or off |
| `blendWidth` | Width of the soft edge at the centre line, in metres at the avatar's own scale |
| `leftDirection` | `Automatic`, `NegativeX` or `PositiveX` |
| `overrideCenter`, `centerX` | The centre line set by hand: its X, measured from the avatar root |
| `upperLipReferences`, `lowerLipReferences` | Names of the blendshapes that show where the lips are. Empty = automatic. |
| `mouthOpenReferences` | Names of blendshapes that open the mouth. They show where the lips are when there is no blendshape for each lip. Empty = the `aa` viseme of the avatar descriptor, or a blendshape named `jawOpen`. |
| `overrides` | Manual changes for single keys: `key` (tracking key name), `source` (blendshape name), `splitSide`, `skip`, `multiplier` |

A field that the text does not have keeps its default. This is how an older file stays valid when a new field is added.

## Rules of the format

- **Names only.** A profile has no reference to an object or an asset of a project, and no IDs. A new setting must follow this rule.
- **The generated meshes are not in it.** They are a cache. The other project makes them again from its own model.
- **An import is checked two times.**
  1. The text: not JSON, not a profile, or a newer format is an error, and nothing is changed. A value that is not valid is made valid with a warning.
  2. The avatar: a mesh name that the avatar does not have, or an override with a source blendshape that the mesh does not have, is shown in a dialog and in the Console. The settings are kept as imported, so that the user can correct them.
- **An override for a name that is not a tracking key is kept** and reported. It has no effect.

## When the format changes

- A new field with a safe default needs no new format number.
- A change to the meaning of a field needs a new number: increase `ConverterProfile.CurrentFormat`, and add a step in `ProfileIO.Read` that changes older profiles to the new meaning.
- A profile with a higher number than the tool knows is refused with a message to update the package.
