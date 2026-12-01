namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public sealed class ScenePopupContent : PopupWindowContent
    {
        private const float WindowWidth = 420f;
        private const float WindowHeight = 430f;
        private const float RowHeight = 38f;
        private const float RowSpacing = 2f;
        private const string SearchControlName = "RapidoPlay.SceneSearch";

        private readonly List<CachedScene> _cachedScenes = new();
        private readonly List<CachedScene> _visibleScenes = new();

        private Vector2 _scrollPosition;
        private Texture2D _sceneIcon;
        private GUIStyle _titleStyle;
        private GUIStyle _sceneNameStyle;
        private GUIStyle _scenePathStyle;
        private GUIStyle _indexStyle;
        private GUIStyle _statusStyle;
        private string _currentScenePath;
        private bool _scenesDirty;
        private bool _filterDirty;
        private bool _focusSearch = true;
        private string _searchText = string.Empty;
        private bool _favoritesOnly;
        private SceneFavorites _favorites;

        private readonly struct CachedScene
        {
            public CachedScene(int buildIndex, string path, string guid, bool isMissing)
            {
                BuildIndex = buildIndex;
                Path = path;
                Guid = guid;
                Name = System.IO.Path.GetFileNameWithoutExtension(path);
                Directory = GetSceneDirectory(path);
                IsMissing = isMissing;
            }

            public int BuildIndex { get; }
            public string Path { get; }
            public string Guid { get; }
            public string Name { get; }
            public string Directory { get; }
            public bool IsMissing { get; }

            private static string GetSceneDirectory(string path)
            {
                var directory = System.IO.Path.GetDirectoryName(path);
                return string.IsNullOrEmpty(directory)
                    ? string.Empty
                    : directory.Replace('\\', '/');
            }
        }

        public override void OnOpen()
        {
            _favorites = new SceneFavorites("RapidoPlay.FavoriteSceneGuids." + Hash128.Compute(Application.dataPath));
            CacheBuildScenes();
            FilterScenes();
            _currentScenePath = SceneManager.GetActiveScene().path;
            _sceneIcon = EditorGUIUtility.IconContent("SceneAsset Icon").image as Texture2D;
            EditorBuildSettings.sceneListChanged += InvalidateScenes;
            EditorApplication.projectChanged += InvalidateScenes;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        public override void OnClose()
        {
            EditorBuildSettings.sceneListChanged -= InvalidateScenes;
            EditorApplication.projectChanged -= InvalidateScenes;
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        }

        private void InvalidateScenes()
        {
            _scenesDirty = true;
            editorWindow?.Repaint();
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state) => InvalidateScenes();

        private static bool CanOpenScene => !EditorApplication.isPlayingOrWillChangePlaymode
            && !EditorApplication.isCompiling && !EditorApplication.isUpdating;

        private void RefreshScenesIfNeeded()
        {
            // Keep the control list identical between Layout and Repaint.
            // A mouse press must keep addressing the same scene until it is released.
            if (Event.current.type != EventType.Layout || GUIUtility.hotControl != 0)
                return;

            if (_scenesDirty)
            {
                CacheBuildScenes();
                _scenesDirty = false;
                _filterDirty = true;
            }

            if (_filterDirty)
                FilterScenes();

            _currentScenePath = SceneManager.GetActiveScene().path;
        }

        public override Vector2 GetWindowSize() => new(WindowWidth, WindowHeight);

        public override void OnGUI(Rect rect)
        {
            RefreshScenesIfNeeded();
            EnsureStyles();
            DrawHeader();
            DrawSearch();

            if (_cachedScenes.Count == 0)
                DrawEmptyState();
            else if (_visibleScenes.Count == 0)
                DrawNoMatchesState();
            else
                DrawSceneList();

            GUILayout.FlexibleSpace();
            DrawFooter();

            if (_scenesDirty || _filterDirty
                || (Event.current.type == EventType.MouseMove && EditorWindow.mouseOverWindow == editorWindow))
                editorWindow.Repaint();
        }

        private void CacheBuildScenes()
        {
            _cachedScenes.Clear();
            var buildIndex = 0;

            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled)
                    continue;

                var isMissing = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) == null;
                // The build entry retains its GUID even when the scene asset is missing.
                _cachedScenes.Add(new CachedScene(buildIndex, scene.path, scene.guid.ToString(), isMissing));
                buildIndex++;
            }
        }

        internal static bool MatchesSearch(string path, string query) =>
            path.IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

        private void FilterScenes()
        {
            _visibleScenes.Clear();
            foreach (var scene in _cachedScenes)
            {
                if (MatchesSearch(scene.Path, _searchText) && (!_favoritesOnly || _favorites.Contains(scene.Guid)))
                    _visibleScenes.Add(scene);
            }

            // Favorites move only in this menu; the actual build order never changes.
            _visibleScenes.Sort((left, right) =>
            {
                var favoriteOrder = _favorites.Contains(right.Guid).CompareTo(_favorites.Contains(left.Guid));
                return favoriteOrder != 0 ? favoriteOrder : left.BuildIndex.CompareTo(right.BuildIndex);
            });
            _filterDirty = false;
            _scrollPosition = Vector2.zero;
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                EditorGUI.BeginChangeCheck();
                GUI.SetNextControlName(SearchControlName);
                _searchText = EditorGUILayout.TextField(_searchText, EditorStyles.toolbarSearchField);
                if (GUILayout.Button(new GUIContent("×", "Clear search"), EditorStyles.miniButton, GUILayout.Width(24f)))
                {
                    _searchText = string.Empty;
                    _focusSearch = true;
                    _filterDirty = true;
                }

                _favoritesOnly = GUILayout.Toggle(_favoritesOnly, "Favorites", EditorStyles.miniButton, GUILayout.Width(70f));
                if (EditorGUI.EndChangeCheck())
                    _filterDirty = true;
                GUILayout.Space(12f);
            }

            if (_focusSearch)
            {
                EditorGUI.FocusTextInControl(SearchControlName);
                _focusSearch = false;
            }

            GUILayout.Space(8f);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft
            };
            _sceneNameStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Clip
            };
            _scenePathStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.LowerLeft,
                clipping = TextClipping.Clip
            };
            _indexStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.MiddleCenter
            };
            _statusStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 9
            };
        }

        private void DrawHeader()
        {
            GUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                GUILayout.Label("PLAY MODE SCENE", _titleStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{_visibleScenes.Count} / {_cachedScenes.Count} scenes", EditorStyles.centeredGreyMiniLabel);
                GUILayout.Space(12f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                GUILayout.Label("Click a name to select it. Use the scene icon to open it.", EditorStyles.centeredGreyMiniLabel);
                GUILayout.Space(12f);
            }

            GUILayout.Space(8f);
        }

        private void DrawSceneList()
        {
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
            var selectedScenePath = RapidoPlayEditor.SelectedScenePath;

            foreach (var scene in _visibleScenes)
            {
                DrawSceneRow(scene, selectedScenePath);
                GUILayout.Space(RowSpacing);
            }

            GUILayout.EndScrollView();
        }

        private void DrawSceneRow(CachedScene scene, string selectedScenePath)
        {
            var rowRect = GUILayoutUtility.GetRect(0f, RowHeight, GUILayout.ExpandWidth(true));
            rowRect.x += 8f;
            rowRect.width -= 16f;

            var isCurrent = string.Equals(_currentScenePath, scene.Path, StringComparison.Ordinal);
            var isSelected = string.Equals(selectedScenePath, scene.Path, StringComparison.Ordinal);
            var isHovered = rowRect.Contains(Event.current.mousePosition);
            DrawRowBackground(rowRect, isCurrent, isSelected, isHovered);

            var favoriteRect = new Rect(rowRect.x + 4f, rowRect.y + 7f, 24f, 24f);
            var iconRect = new Rect(favoriteRect.xMax + 2f, rowRect.y + 7f, 24f, 24f);
            var indexRect = new Rect(iconRect.xMax + 2f, rowRect.y, 26f, RowHeight);
            var statusWidth = scene.IsMissing ? 54f : isCurrent && isSelected ? 72f : 52f;
            var statusRect = new Rect(rowRect.xMax - statusWidth - 8f, rowRect.y, statusWidth, RowHeight);
            var contentRect = new Rect(indexRect.xMax + 4f, rowRect.y + 4f, statusRect.x - indexRect.xMax - 8f, RowHeight - 8f);
            var nameRect = new Rect(contentRect.x, contentRect.y, contentRect.width, 16f);
            var pathRect = new Rect(contentRect.x, contentRect.y + 14f, contentRect.width, 15f);

            var isFavorite = _favorites.Contains(scene.Guid);
            using (new EditorGUI.DisabledScope(scene.IsMissing && !isFavorite))
            {
                var favoriteContent = new GUIContent(isFavorite ? "★" : "☆", isFavorite ? "Remove from favorites" : "Add to favorites");
                if (GUI.Button(favoriteRect, favoriteContent, EditorStyles.miniButton))
                {
                    _favorites.SetFavorite(scene.Guid, !isFavorite);
                    _filterDirty = true;
                    editorWindow.Repaint();
                }
            }

            using (new EditorGUI.DisabledScope(scene.IsMissing))
            {
                using (new EditorGUI.DisabledScope(!CanOpenScene))
                {
                    var tooltip = CanOpenScene ? "Open scene" : "Stop Play Mode and wait for the Editor to finish before opening a scene";
                    if (GUI.Button(iconRect, new GUIContent(_sceneIcon, tooltip), GUIStyle.none))
                        OpenScene(scene.Path);
                }

                if (GUI.Button(contentRect, GUIContent.none, GUIStyle.none))
                {
                    RapidoPlayEditor.SelectScene(scene.Path);
                    editorWindow.Close();
                }
            }

            GUI.Label(indexRect, scene.BuildIndex.ToString(), _indexStyle);
            GUI.Label(nameRect, new GUIContent(scene.Name, scene.Path), _sceneNameStyle);
            GUI.Label(pathRect, new GUIContent(scene.Directory, scene.Path), _scenePathStyle);
            DrawStatus(statusRect, scene.IsMissing, isCurrent, isSelected);
        }

        private static void DrawRowBackground(Rect rect, bool isCurrent, bool isSelected, bool isHovered)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var isDark = EditorGUIUtility.isProSkin;
            Color color;

            if (isCurrent && isSelected)
                color = isDark ? new Color(0.25f, 0.30f, 0.25f) : new Color(0.82f, 0.88f, 0.80f);
            else if (isSelected)
                color = isDark ? new Color(0.25f, 0.21f, 0.15f) : new Color(0.94f, 0.87f, 0.74f);
            else if (isCurrent)
                color = isDark ? new Color(0.15f, 0.23f, 0.27f) : new Color(0.80f, 0.89f, 0.93f);
            else if (isHovered)
                color = isDark ? new Color(0.26f, 0.26f, 0.26f) : new Color(0.84f, 0.84f, 0.84f);
            else
                color = isDark ? new Color(0.20f, 0.20f, 0.20f) : new Color(0.91f, 0.91f, 0.91f);

            EditorGUI.DrawRect(rect, color);
        }

        private void DrawStatus(Rect rect, bool isMissing, bool isCurrent, bool isSelected)
        {
            var previousColor = GUI.contentColor;

            if (isMissing)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.86f, 0.57f, 0.34f)
                    : new Color(0.62f, 0.29f, 0.12f);
                GUI.Label(rect, "MISSING", _statusStyle);
            }
            else if (isCurrent && isSelected)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.77f, 0.70f, 0.46f)
                    : new Color(0.42f, 0.35f, 0.12f);
                GUI.Label(rect, "OPEN · PLAY", _statusStyle);
            }
            else if (isSelected)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.88f, 0.65f, 0.32f)
                    : new Color(0.58f, 0.36f, 0.08f);
                GUI.Label(rect, "PLAY", _statusStyle);
            }
            else if (isCurrent)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.48f, 0.70f, 0.82f)
                    : new Color(0.20f, 0.43f, 0.55f);
                GUI.Label(rect, "OPEN", _statusStyle);
            }

            GUI.contentColor = previousColor;
        }

        private void DrawEmptyState()
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label("No enabled scenes", _titleStyle, GUILayout.ExpandWidth(true));
            GUILayout.Label(
                "Add and enable at least one scene in the active Build Profile.",
                EditorStyles.wordWrappedMiniLabel,
                GUILayout.ExpandWidth(true));
            GUILayout.FlexibleSpace();
        }

        private void DrawNoMatchesState()
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label(_favoritesOnly ? "No matching favorites" : "No matching scenes", _titleStyle);
            GUILayout.Label(
                _favoritesOnly ? "Turn off Favorites to see all enabled scenes and star the ones you use often." : "Try part of a scene name or folder path.",
                EditorStyles.wordWrappedMiniLabel);
            GUILayout.FlexibleSpace();
        }

        private static void DrawFooter()
        {
            var lineRect = EditorGUILayout.GetControlRect(false, 1f);
            EditorGUI.DrawRect(lineRect, EditorGUIUtility.isProSkin
                ? new Color(0.32f, 0.32f, 0.32f)
                : new Color(0.68f, 0.68f, 0.68f));

            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                if (GUILayout.Button("Open Build Profiles…", GUILayout.Height(28f)))
                    RapidoPlayEditor.OpenBuildProfiles();
                GUILayout.Space(8f);
            }
            GUILayout.Space(8f);
        }

        private void OpenScene(string path)
        {
            if (!CanOpenScene)
                return;

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (sceneAsset == null)
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // Saving can invoke callbacks that move/delete assets or change Editor state.
            if (!CanOpenScene || sceneAsset == null)
                return;

            var currentPath = AssetDatabase.GetAssetPath(sceneAsset);
            if (string.IsNullOrEmpty(currentPath))
                return;

            EditorSceneManager.OpenScene(currentPath, OpenSceneMode.Single);
            editorWindow.Close();
        }
    }
}
