# Unified Face Tools

A Unity editor plugin for VRChat avatars that deals with face tracking blendshapes, distributed as a VPM package through a VCC listing.

<p align="center">
  <a href="https://virtuallyaverage.github.io/UnifiedFaceTools/">
    <img src="https://img.shields.io/badge/Add_to_VCC_or_ALCOM-Unified_Face_Tools-2ea44f?style=for-the-badge" alt="Add Unified Face Tools to VCC or ALCOM" height="44">
  </a>
</p>

The button opens the listing page, which has an **Add to VCC** button. To add the listing by hand in VCC or ALCOM, use this URL:

```
https://virtuallyaverage.github.io/UnifiedFaceTools/index.json
```

**Status: early development.** The package can make left/right and upper/lower lip blendshapes from an avatar's ARKit blendshapes at build time, with no change to the avatar. It has no inspector yet: the settings are the plain fields of one component. It is tested on made-up meshes and on one real avatar, and not yet in a real upload. See [Docs/arkit-to-unified-expressions.md](Docs/arkit-to-unified-expressions.md) for what is built.

## Goals

1. Many avatars are built with the ARKit blendshape set, while VRChat face tracking is built around Unified Expressions. The first goal is to close that gap.
2. Later: an editor that walks through creating and modifying facial expressions from scratch.

## Repository layout

The repository root is a Unity project, following VRChat's [template-package](https://github.com/vrchat-community/template-package).

| Path | Purpose |
| --- | --- |
| `Packages/com.virtuallyaverage.unified-face-tools/` | The package that gets released. All plugin code goes here. |
| `Packages/com.vrchat.core.bootstrap/` | VRChat's bootstrapper. Downloads the VPM resolver when the project is opened from Unity Hub. |
| `Packages/vpm-manifest.json` | VPM packages for the development project (VRChat Avatars SDK, and VRCFury and Poiyomi Toon for test avatars). The packages are restored on open and not committed. |
| `Assets/` | Scratch space for test avatars and scenes. Not part of the release, and ignored by git: avatars are often paid products. |
| `Website/` | Landing page template for the listing, published to GitHub Pages. |
| `.github/workflows/` | `release.yml` builds a release, `build-listing.yml` builds the VPM listing. |

## Development setup

1. Install Unity **2022.3.22f1** (the version VRChat requires).
2. Add this folder as an existing project in ALCOM or the VRChat Creator Companion and let it resolve the packages, or open it from Unity Hub and let the bootstrapper do it.
3. Every file and folder inside the package needs its `.meta` file committed. Unity generates them; do not leave them out of a commit.
4. The `Core` assembly has no Unity references. Its tests run with the .NET SDK and no Unity: `cd Tests/Core.Tests && dotnet test`.

## Publishing setup (one time, on GitHub)

1. Create the GitHub repository and push.
2. In the repository settings, add a **repository variable** (not a secret) named `PACKAGE_NAME` with the value `com.virtuallyaverage.unified-face-tools`.
3. In Settings → Pages, set the source to **GitHub Actions**.

## Releasing

1. Set the new `version` in `Packages/com.virtuallyaverage.unified-face-tools/package.json` and update `CHANGELOG.md`.
2. Run the **Build Release** workflow. It tags the version and attaches the `.zip`, the `.unitypackage`, and `package.json` to a GitHub release.
3. **Build Repo Listing** runs afterwards and publishes the listing to GitHub Pages.

The listing URL to add in VCC or ALCOM is `https://virtuallyaverage.github.io/UnifiedFaceTools/index.json`.

## License

[MIT](LICENSE)
