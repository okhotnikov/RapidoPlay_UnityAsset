# RapidoPlay for Unity

![GitHub release (latest by date)](https://img.shields.io/github/v/release/okhotnikov/RapidoPlay_UnityAsset) ![GitHub License](https://img.shields.io/github/license/okhotnikov/RapidoPlay_UnityAsset)

RapidoPlay adds fast scene selection and Play Mode controls to the customizable Unity main toolbar. It uses Unity's public toolbar API and does not rely on reflection to inject controls into the toolbar.

## Requirements

- Unity 6.3 or newer. The public customizable main-toolbar API used by RapidoPlay was introduced in Unity 6.3.
- At least one enabled scene in the active Build Profile for **Play First Scene**.

The [Unity compatibility review](docs/unity-compatibility-review.md) records the static API review against Unity 6.3 LTS and 6.6 and the checks that still require an Editor run.

## Installation

1. Open **Window > Package Manager**.
2. Click `+` and choose **Add package from git URL...**.
3. Enter:

   `https://github.com/okhotnikov/RapidoPlay_UnityAsset.git`

To install a specific release, append its tag:

`https://github.com/okhotnikov/RapidoPlay_UnityAsset.git#v1.0.1`

You can also download the `com.eokhotnikov.rapidoplay-*.tgz` archive from a GitHub Release and use **Add package from tarball...**.

## Enable the toolbar controls

Custom toolbar elements can be shown or hidden by each Unity layout.

1. Open the toolbar's **More (`⋮`)** menu, or right-click an empty toolbar area.
2. Open the **RapidoPlay** section.
3. Enable any of these controls:
   - `SceneSwitcher`
   - `PlaySelectedSceneButton`
   - `PlayFirstSceneButton`
4. In toolbar Edit Mode, drag the controls into the preferred order.

![Toolbar More menu](docs/images/toolbar_more_menu.png)

![Enable RapidoPlay controls](docs/images/enable_tools.png)

## Usage

- **Scene Switcher** lists enabled scenes from the active Build Profile. Click a row to make it the Play Mode target, or click its scene icon to open it for editing.
- **Search** filters scenes by any part of their name or project path, ignoring case and surrounding whitespace. Use `×` to clear the search.
- **Favorites**: click a scene's star to keep it at the top of the menu. Toggle **Favorites** to show only starred scenes; search also works within this filter. The displayed build indices and Build Profile order are unchanged.
- **Play Selected Scene** enters Play Mode from the selected scene.
- **Play First Scene** enters Play Mode from build index `0`, meaning the first enabled scene in the active Build Profile.
- Click either RapidoPlay play button while the Editor is playing to stop Play Mode.

The selected scene and favorites are stored locally per Unity project by asset GUID, so renaming or moving a scene keeps its identity and different projects do not overwrite each other's preferences. Favorites remain saved when a scene is disabled or absent from the active Build Profile; it reappears as a favorite when enabled again. A missing scene cannot be selected, opened, or newly starred, but an existing star can be removed while its build entry remains in the list.

RapidoPlay temporarily overrides `EditorSceneManager.playModeStartScene` and restores the previous value after Play Mode ends or a start request is cancelled. Opening a scene for editing is disabled during Play Mode, transitions, compilation, and asset import. The menu refreshes after scene-list and project changes.

## Tests

Editor tests are in `Tests/Editor`. In a consuming project with Unity Test Framework, add `"com.eokhotnikov.rapidoplay"` to the `testables` array in `Packages/manifest.json`, then use the Edit Mode tab of Test Runner. The tests cover search matching and local favorite persistence and use temporary preference keys cleaned up after each test. They do not enter Play Mode.

These tests were authored and statically checked, but were not executed during the compatibility review. See the review for the manual checks covering Play Mode, asset moves, Build Profiles, and UI interactions.

## Publishing a release

RapidoPlay follows the same release flow as MyLocalization. Prepare the version commit and matching tag from a clean `main` branch:

```bash
./scripts~/prepare-release.sh patch
# or: ./scripts~/prepare-release.sh 1.1.0
```

Review the generated commit and tag, then push them together:

```bash
git push origin main v1.0.2
```

The tag workflow verifies that the tag matches `package.json`, builds a Unity-compatible `.tgz`, and publishes a GitHub Release with generated release notes.

## License

RapidoPlay is available under the [MIT License](LICENSE.md).
