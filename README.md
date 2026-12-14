# RapidoPlay for Unity

![GitHub release (latest by date)](https://img.shields.io/github/v/release/okhotnikov/RapidoPlay) ![GitHub License](https://img.shields.io/github/license/okhotnikov/RapidoPlay)

RapidoPlay adds fast scene selection and Play Mode controls to the customizable Unity main toolbar. It uses Unity's public toolbar API and does not rely on reflection to inject controls into the toolbar.

## Requirements

- Unity 6.3 or newer. The public customizable main-toolbar API used by RapidoPlay was introduced in Unity 6.3.
- At least one enabled scene in the active Build Profile for **Play First Scene**.

The [Unity compatibility review](docs/unity-compatibility-review.md) records the static API review against Unity 6.3 LTS and 6.6 and the checks that still require an Editor run.

## Installation

1. Open **Window > Package Manager**.
2. Click `+` and choose **Add package from git URL...**.
3. Enter:

   `https://github.com/okhotnikov/RapidoPlay.git`

To install a specific release, append its tag:

`https://github.com/okhotnikov/RapidoPlay.git#v1.2.0`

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

- **Scene Switcher** has three lists: **Build Profile** (enabled build scenes), **All Scenes** (all scenes under `Assets`), and **Recent** (the last 12 scenes used through RapidoPlay). Click a name to make it the Play Mode target.
- **Search** filters the current list by any part of the scene name or project path, ignoring case and surrounding whitespace. Use `×` to clear the search. If no rows match, **Clear filters** also turns off **Favorites only**.
- Click the star or its **Favorite** label to save a scene for this project. A filled star and **Favorited** mark saved scenes. Click again to remove one. **Favorites only** filters the current list and works with search. Build Profile and All Scenes show favorites first. Recent keeps its time order.
- **Play Selected Scene** enters Play Mode from any selected scene, including scenes outside the active Build Profile. A `—` instead of a build index means the scene is not enabled in that profile. RapidoPlay does not add scenes to the build list.
- **Play First Scene** enters Play Mode from build index `0`, meaning the first enabled scene in the active Build Profile.
- The toolbar cube marks the selected scene and **1** marks the first enabled scene. During Play Mode both triangles become stop squares. Click either to stop.
- **Open alone** opens the scene by itself, with Unity's save/cancel prompt for modified scenes. **Add to open scenes** loads it alongside the current scenes and keeps the active scene and Play Mode target. The picker stays open so you can add another. A loaded scene shows **Already open**.

Recent records scene selection, successful opening, and successful entry into Play Mode through RapidoPlay. Reusing a scene moves it to the front without duplicates. Recent always stays in recency order, including when filtering favorites. **Clear Recent** appears in the Recent tab and clears only history. Missing assets are hidden from Recent; their GUIDs remain until cleared or evicted so an asset restored with the same GUID can reappear.

`ACTIVE` marks the current active scene, `OPEN` marks another loaded scene, and `PLAY` marks the chosen Play Mode target. The footer shows the Play target even when it is filtered out. Opening a scene additively keeps that target.

### Keyboard commands

Press **Alt+Shift+R** (**Option+Shift+R** on macOS), or use **Tools > RapidoPlay > Open Scene Picker**, to open a resizable utility window with the same scene browser. The toolbar dropdown remains available. The outline follows the same scene when favorites or recent history reorder the rows. Changing the search, filter or tab starts at the first available result. Both pickers support these keys.

| Key | Action |
| --- | --- |
| Up / Down | Move the outlined keyboard target, skipping missing scenes |
| Enter | Select the target for Play Mode and close the picker |
| Shift+Enter | Open the target normally |
| Alt+Enter / Option+Enter | Open the target additively |
| Escape | Clear a nonempty search; otherwise close the picker |

Find **RapidoPlay** in Unity's **Edit > Shortcuts** to rebind the picker or assign keys to **Play Selected or Stop**, **Play First or Stop**, **Open Selected Scene**, and **Open Selected Additively**. The latter commands have no default bindings. All commands are also under **Tools > RapidoPlay**. Unity's Shortcut Manager handles any conflicts with your existing bindings.

The selected scene, favorites, and recent history are stored locally per Unity project by asset GUID, so renaming or moving a scene keeps its identity and different projects do not overwrite each other's preferences. Selection and favorites remain saved when a scene is disabled or absent from the active Build Profile; use All Scenes or Recent to reach it. A missing scene cannot be selected, opened, or newly starred, but an existing star can be removed while its build entry remains in the list. Moving the project folder itself creates a new preference scope.

RapidoPlay temporarily overrides `EditorSceneManager.playModeStartScene` and restores the previous value after Play Mode ends or a start request is cancelled. Opening a scene for editing is disabled during Play Mode, transitions, compilation, and asset import. The menu refreshes after scene-list and project changes.

## Tests

Editor tests are in `Tests/Editor`. In a consuming project with Unity Test Framework, add `"com.eokhotnikov.rapidoplay"` to the `testables` array in `Packages/manifest.json`, then use the Edit Mode tab of Test Runner. The tests cover search, favorites, history persistence/eviction, stable list ordering, and keyboard target navigation. They use temporary preference keys cleaned up after each test and do not enter Play Mode.

On 2026-12-14, all 42 Edit Mode cases passed in a temporary Unity 6000.3.28f1 project with Test Framework 1.6.0. The suite includes a scene move, reuse of the old path and deletion of the original asset. The earlier compatibility review lists additional manual checks for Play Mode and Build Profiles.

The [feature research report](<reports/Новые функции RapidoPlay.md>) compares similar Asset Store and open-source tools and explains the four scene-workflow additions. Ideas were implemented with public Unity APIs; no third-party code or asset dependency was added.

## Publishing a release

RapidoPlay follows the same release flow as MyLocalization. Prepare the version commit and matching tag from a clean `main` branch:

```bash
./scripts~/prepare-release.sh patch
# or: ./scripts~/prepare-release.sh 1.2.0
```

Review the generated commit and tag, then push them together:

```bash
git push origin main v1.2.0
```

The tag workflow verifies that the tag matches `package.json`, builds a Unity-compatible `.tgz`, and publishes a GitHub Release with generated release notes.

## License

RapidoPlay is available under the [MIT License](LICENSE.md).
