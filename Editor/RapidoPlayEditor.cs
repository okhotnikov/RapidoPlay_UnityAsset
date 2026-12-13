namespace RapidoPlay
{
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEditor.Toolbars;
    using UnityEngine;

    [InitializeOnLoad]
    public static class RapidoPlayEditor
    {
        private const string ToolbarRoot = "RapidoPlay/";
        // Keep these IDs stable: Unity stores toolbar visibility and placement by element ID.
        private const string SceneSwitcherId = ToolbarRoot + "SceneSwitcher";
        private const string PlaySelectedSceneId = ToolbarRoot + "PlaySelectedSceneButton";
        private const string PlayFirstSceneId = ToolbarRoot + "PlayFirstSceneButton";

        private const string LegacySelectedScenePrefKey = "MyCustomSelectedScene";
        private const string SelectedScenePrefPrefix = "RapidoPlay.SelectedSceneGuid.";
        private const string SelectedSceneMigrationPrefPrefix = "RapidoPlay.SelectedSceneMigrated.";
        private const string StartSceneOverrideActiveKey = "RapidoPlay.StartSceneOverride.Active";
        private const string PreviousStartSceneGuidKey = "RapidoPlay.StartSceneOverride.PreviousGuid";

        private const string ToolbarIconsPath = "Packages/com.eokhotnikov.rapidoplay/Editor/Icons/";
        private const string OnPlayPostfix = "_onPlay";
        private const int MaxSceneNameLength = 18;

        private static string ProjectKeySuffix => Hash128.Compute(Application.dataPath).ToString();
        private static string SelectedScenePrefKey => SelectedScenePrefPrefix + ProjectKeySuffix;
        private static string SelectedSceneMigrationPrefKey => SelectedSceneMigrationPrefPrefix + ProjectKeySuffix;
        internal static SceneHistory History { get; } = new("RapidoPlay.RecentSceneGuids." + ProjectKeySuffix);
        internal static SceneFavorites Favorites { get; } = new("RapidoPlay.FavoriteSceneGuids." + ProjectKeySuffix);

        public static string SelectedScenePath
        {
            get
            {
                MigrateLegacySelectionIfNeeded();

                var guid = EditorPrefs.GetString(SelectedScenePrefKey, string.Empty);
                if (string.IsNullOrEmpty(guid))
                    return string.Empty;

                var path = SceneCatalog.ResolvePath(guid);
                if (!string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    return path;

                if (!EditorApplication.isUpdating && !EditorApplication.isCompiling)
                    EditorPrefs.DeleteKey(SelectedScenePrefKey);
                return string.Empty;
            }
            private set
            {
                if (string.IsNullOrEmpty(value))
                {
                    EditorPrefs.DeleteKey(SelectedScenePrefKey);
                    return;
                }

                var guid = AssetDatabase.AssetPathToGUID(value);
                if (string.IsNullOrEmpty(guid))
                    EditorPrefs.DeleteKey(SelectedScenePrefKey);
                else
                    EditorPrefs.SetString(SelectedScenePrefKey, guid);
            }
        }

        static RapidoPlayEditor()
        {
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorBuildSettings.sceneListChanged += HandleSceneListChanged;
            EditorApplication.projectChanged += RefreshToolbar;
            EditorApplication.delayCall += RestoreStartSceneAfterInterruptedPlayMode;
            // Domain reload drops delegates, but SessionState retains the pending override.
            if (SessionState.GetBool(StartSceneOverrideActiveKey, false))
                WatchStartSceneOverride();
        }

        [MainToolbarElement(SceneSwitcherId, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 0)]
        public static MainToolbarElement CreateSceneSwitcher()
        {
            var path = SelectedScenePath;
            var sceneName = string.IsNullOrEmpty(path)
                ? "Select Scene"
                : Truncate(Path.GetFileNameWithoutExtension(path), MaxSceneNameLength);
            var tooltip = string.IsNullOrEmpty(path)
                ? "Choose a scene to start Play Mode from"
                : $"Play Mode target: {path}";
            var content = new MainToolbarContent(sceneName, tooltip);

            return new MainToolbarDropdown(content, rect =>
            {
                PopupWindow.Show(rect, new ScenePopupContent());
            });
        }

        [MainToolbarElement(PlaySelectedSceneId, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 1)]
        public static MainToolbarElement CreatePlaySelectedSceneButton()
        {
            var content = CreatePlayButtonContent(
                "PlaySelectedSceneButton",
                EditorApplication.isPlaying ? "Stop Play Mode" : "Play the selected scene");

            return new MainToolbarButton(content, PlaySelectedScene);
        }

        [MainToolbarElement(PlayFirstSceneId, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 2)]
        public static MainToolbarElement CreatePlayFirstSceneButton()
        {
            var content = CreatePlayButtonContent(
                "PlayFirstSceneButton",
                EditorApplication.isPlaying ? "Stop Play Mode" : "Play from build index 0");

            return new MainToolbarButton(content, PlayFirstScene);
        }

        internal static void PlaySelectedScene()
        {
            if (StopPlayModeOrWaitForTransition())
                return;

            var path = SelectedScenePath;
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("No Scene Selected",
                    "Choose a scene in RapidoPlay before starting Play Mode.", "OK");
                return;
            }

            // A Play Mode start scene need not be included in the player's build list.
            StartFromScene(path);
        }

        internal static void PlayFirstScene()
        {
            if (StopPlayModeOrWaitForTransition())
                return;

            if (!TryGetFirstEnabledBuildScene(out var scene))
            {
                if (EditorUtility.DisplayDialog("No Enabled Scenes",
                        "The active Build Profile has no enabled scenes.", "Open Build Profiles", "Cancel"))
                    OpenBuildProfiles();
                return;
            }

            var path = SceneCatalog.ResolvePath(scene.guid.ToString());
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("Scene Asset Missing",
                    $"The first enabled scene could not be found.\n{scene.path}", "OK");
                return;
            }
            StartFromScene(path);
        }

        public static void SelectScene(string path) => TrySelectScene(path);

        internal static bool TrySelectScene(string path)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating
                || string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                return false;

            SelectedScenePath = path;
            RecordSceneUse(path);
            RefreshToolbar();
            return true;
        }

        internal static void RecordSceneUse(string path)
        {
            if (!string.IsNullOrEmpty(path))
                History.Record(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets));
        }

        public static void OpenBuildProfiles()
        {
            if (EditorApplication.ExecuteMenuItem("File/Build Profiles"))
                return;

            EditorWindow.GetWindow<BuildPlayerWindow>();
        }

        private static MainToolbarContent CreatePlayButtonContent(string iconName, string tooltip)
        {
            var displayedIconName = EditorApplication.isPlaying ? iconName + OnPlayPostfix : iconName;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ToolbarIconsPath}{displayedIconName}.png");
            return new MainToolbarContent(icon, tooltip);
        }

        private static bool StopPlayModeOrWaitForTransition()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return true;
            }

            return EditorApplication.isPlayingOrWillChangePlaymode
                || EditorApplication.isCompiling || EditorApplication.isUpdating;
        }

        private static void StartFromScene(string scenePath)
        {
            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (sceneAsset == null)
            {
                EditorUtility.DisplayDialog(
                    "Scene Asset Missing",
                    $"RapidoPlay could not load the scene at:\n{scenePath}",
                    "OK");
                return;
            }

            RememberPreviousStartScene();
            EditorSceneManager.playModeStartScene = sceneAsset;
            WatchStartSceneOverride();
            EditorApplication.isPlaying = true;
        }

        private static void RememberPreviousStartScene()
        {
            if (SessionState.GetBool(StartSceneOverrideActiveKey, false))
                return;

            var previousScene = EditorSceneManager.playModeStartScene;
            var previousPath = previousScene == null ? string.Empty : AssetDatabase.GetAssetPath(previousScene);
            var previousGuid = string.IsNullOrEmpty(previousPath)
                ? string.Empty
                : AssetDatabase.AssetPathToGUID(previousPath);

            SessionState.SetString(PreviousStartSceneGuidKey, previousGuid);
            SessionState.SetBool(StartSceneOverrideActiveKey, true);
        }

        private static void RestorePreviousStartScene()
        {
            if (!SessionState.GetBool(StartSceneOverrideActiveKey, false))
                return;

            var previousGuid = SessionState.GetString(PreviousStartSceneGuidKey, string.Empty);
            var previousPath = SceneCatalog.ResolvePath(previousGuid);
            var previousScene = string.IsNullOrEmpty(previousPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);

            EditorSceneManager.playModeStartScene = previousScene;
            SessionState.EraseString(PreviousStartSceneGuidKey);
            SessionState.EraseBool(StartSceneOverrideActiveKey);
        }

        private static void WatchStartSceneOverride()
        {
            EditorApplication.update -= RestoreStartSceneAfterInterruptedPlayMode;
            EditorApplication.update += RestoreStartSceneAfterInterruptedPlayMode;
        }

        private static void RestoreStartSceneAfterInterruptedPlayMode()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (EditorApplication.isPlaying)
            {
                EditorApplication.update -= RestoreStartSceneAfterInterruptedPlayMode;
                return;
            }

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.update -= RestoreStartSceneAfterInterruptedPlayMode;
                RestorePreviousStartScene();
            }
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(StartSceneOverrideActiveKey, false))
                RecordSceneUse(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));

            if (state == PlayModeStateChange.EnteredEditMode)
            {
                WatchStartSceneOverride();
                RestoreStartSceneAfterInterruptedPlayMode();
            }

            RefreshToolbar();
        }

        private static void HandleSceneListChanged()
        {
            // Selection can now intentionally point outside the active Build Profile.
            RefreshToolbar();
        }

        private static void RefreshToolbar()
        {
            MainToolbar.Refresh(SceneSwitcherId);
            MainToolbar.Refresh(PlaySelectedSceneId);
            MainToolbar.Refresh(PlayFirstSceneId);
        }

        private static bool TryGetFirstEnabledBuildScene(out EditorBuildSettingsScene result)
        {
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled)
                    continue;

                result = scene;
                return true;
            }

            result = null;
            return false;
        }

        private static void MigrateLegacySelectionIfNeeded()
        {
            if (EditorPrefs.GetBool(SelectedSceneMigrationPrefKey, false))
                return;

            if (!EditorPrefs.HasKey(SelectedScenePrefKey) && EditorPrefs.HasKey(LegacySelectedScenePrefKey))
            {
                var legacyPath = EditorPrefs.GetString(LegacySelectedScenePrefKey, string.Empty);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(legacyPath) != null)
                    SelectedScenePath = legacyPath;
            }

            EditorPrefs.SetBool(SelectedSceneMigrationPrefKey, true);
        }

        private static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
                return value;

            return value.Substring(0, maxLength - 1) + "…";
        }
    }
}
