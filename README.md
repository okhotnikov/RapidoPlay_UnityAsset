# RapidoPlay for Unity

![GitHub release (latest by date)](https://img.shields.io/github/v/release/okhotnikov/RapidoPlay_UnityAsset) ![GitHub License](https://img.shields.io/github/license/okhotnikov/RapidoPlay_UnityAsset)

RapidoPlay adds fast scene selection and Play Mode controls to the customizable Unity main toolbar. It uses Unity's public toolbar API and does not rely on reflection to inject controls into the toolbar.

## Requirements

- Unity 6.3 or newer. The public customizable main-toolbar API used by RapidoPlay was introduced in Unity 6.3.
- At least one enabled scene in the active Build Profile for **Play First Scene**.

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
- **Play Selected Scene** enters Play Mode from the selected scene.
- **Play First Scene** enters Play Mode from build index `0`, meaning the first enabled scene in the active Build Profile.
- Click either RapidoPlay play button while the Editor is playing to stop Play Mode.

The selected scene is stored per Unity project by asset GUID, so renaming or moving the scene does not lose the selection and different projects do not overwrite each other's choice. RapidoPlay temporarily overrides `EditorSceneManager.playModeStartScene` and restores the previous value after Play Mode ends.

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
