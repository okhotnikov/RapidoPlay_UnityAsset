# Changelog

## Unreleased

- feat(Editor): browse and play all scenes under Assets, including scenes outside the active Build Profile
- feat(Editor): remember the last 12 used scenes per project and filter or clear recent history
- feat(Editor): add a keyboard scene picker, navigation, and rebindable Shortcut Manager commands
- feat(Editor): open scenes additively while preserving open scenes and the active scene
- fix(Editor): share favorite state between the toolbar popup and keyboard picker
- test(Editor): cover recent history, combined scene filters, stable ordering, and keyboard navigation
- docs: compare Asset Store and open-source scene workflows and document the four additions
- feat(Editor): search enabled scenes by name or path
- feat(Editor): pin project-local favorite scenes and filter the scene menu
- fix(Editor): refresh scene menus after asset and scene-list changes without reordering a pressed row
- fix(Editor): guard scene opening during Play Mode, compilation, and import
- fix(Editor): restore cancelled Play Mode overrides across domain reloads and defer restoration during import
- fix(Editor): use a typed Build Profiles fallback without an assembly-name dependency
- test(Editor): add search and favorite persistence cases (statically checked; not executed)
- docs: record the Unity 6.3 LTS / 6.6 static compatibility review
- fix(Editor): compile the editor-only package without a missing runtime assembly
- fix(Editor): use enabled Build Profile scenes and their actual build indices
- fix(Editor): keep scene selection project-scoped and resilient to asset moves
- fix(Editor): restore the previous Play Mode start scene after RapidoPlay stops
- feat(Editor): stop Play Mode from either RapidoPlay play button
- feat(Editor): refresh the scene popup with clearer open, play, and missing states
- ci: align tagged package releases with MyLocalization

## [1.0.1](https://github.com/okhotnikov/RapidoPlay_UnityAsset/compare/14724e842389c2c8313ad53d783c8ae4365428f4...v1.0.1) (2026-03-23)


### Features

* **CoreLogic:** Clear playModeStartScene after exit from play mode ([40bad63](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/40bad63e2e4d933b0461cd32e0a7dad2ccf9308b))
* **git:** Add changelog ([ccc13c8](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/ccc13c81dc26665b46442a5810b5d1017244da45))
* **git:** Add workflow ([fd699a1](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/fd699a12b7bc8d47b1339759836ede43f78dc35a))
* **git:** Update gitignore ([14724e8](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/14724e842389c2c8313ad53d783c8ae4365428f4))
* **git:** Update readme ([b3b93c9](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/b3b93c9d679aa3798536aa74ae16ab817236da48))
* **Package:** add .npmignore ([4378440](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/4378440f7b55e545a833f0cf0047e4236fda5af1))
* **Package:** Add version 1.0.0 of package ([5f97c78](https://github.com/okhotnikov/RapidoPlay_UnityAsset/commit/5f97c78b92fa50bc489016b29c18d65864a0c64d))
