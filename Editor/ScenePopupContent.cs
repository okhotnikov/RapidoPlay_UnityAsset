namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public sealed class ScenePopupContent : PopupWindowContent
    {
        private const float WindowWidth = 480f;
        private const float WindowHeight = 470f;
        private const float RowHeight = 38f;
        private const float RowSpacing = 2f;
        private const string SearchControlName = "RapidoPlay.SceneSearch";

        private static readonly string[] ScopeLabels = { "Build Profile", "All Scenes", "Recent" };
        private List<SceneEntry> _cachedScenes = new();
        private List<SceneEntry> _visibleScenes = new();
        private readonly EditorWindow _hostWindow;
        private EditorWindow HostWindow => _hostWindow != null ? _hostWindow : editorWindow;
        private readonly HashSet<string> _openScenePaths = new(StringComparer.Ordinal);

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
        private SceneScope _scope;
        private SceneScope _cachedScope;
        private int _keyboardIndex = -1;
        private float _listViewportHeight = 220f;

        public ScenePopupContent() { }
        internal ScenePopupContent(EditorWindow hostWindow) => _hostWindow = hostWindow;

        public override void OnOpen()
        {
            _favorites = RapidoPlayEditor.Favorites;
            CacheScenes();
            FilterScenes();
            RefreshOpenScenes();
            _sceneIcon = EditorGUIUtility.IconContent("SceneAsset Icon").image as Texture2D;
            EditorBuildSettings.sceneListChanged += InvalidateScenes;
            EditorApplication.projectChanged += InvalidateScenes;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            RapidoPlayEditor.History.Changed += InvalidateScenes;
            _favorites.Changed += InvalidateFilter;
        }

        public override void OnClose()
        {
            EditorBuildSettings.sceneListChanged -= InvalidateScenes;
            EditorApplication.projectChanged -= InvalidateScenes;
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            RapidoPlayEditor.History.Changed -= InvalidateScenes;
            _favorites.Changed -= InvalidateFilter;
        }

        private void InvalidateScenes()
        {
            _scenesDirty = true;
            HostWindow?.Repaint();
        }

        private void InvalidateFilter()
        {
            _filterDirty = true;
            HostWindow?.Repaint();
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state) => InvalidateScenes();

        private void RefreshScenesIfNeeded()
        {
            // Keep the control list identical between Layout and Repaint.
            // A mouse press must keep addressing the same scene until it is released.
            if (Event.current.type != EventType.Layout || GUIUtility.hotControl != 0)
                return;

            if (_scenesDirty)
            {
                CacheScenes();
                _scenesDirty = false;
                _filterDirty = true;
            }

            if (_filterDirty)
                FilterScenes();

            RefreshOpenScenes();
        }

        private void RefreshOpenScenes()
        {
            _currentScenePath = SceneManager.GetActiveScene().path;
            _openScenePaths.Clear();
            for (var index = 0; index < SceneManager.sceneCount; index++)
            {
                var scene = SceneManager.GetSceneAt(index);
                if (scene.isLoaded)
                    _openScenePaths.Add(scene.path);
            }
        }

        public override Vector2 GetWindowSize() => new(WindowWidth, WindowHeight);

        public override void OnGUI(Rect rect)
        {
            RefreshScenesIfNeeded();
            EnsureStyles();
            if (HandleKeyboard())
                return;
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
                || (Event.current.type == EventType.MouseMove && EditorWindow.mouseOverWindow == HostWindow))
                HostWindow.Repaint();
        }

        private void CacheScenes()
        {
            _cachedScope = _scope;
            _cachedScenes = SceneCatalog.Load(_cachedScope, RapidoPlayEditor.History.Guids);
        }

        private void FilterScenes()
        {
            _visibleScenes = SceneCatalog.Filter(_cachedScenes, _searchText, _favoritesOnly,
                _favorites, _cachedScope == SceneScope.Recent);
            _keyboardIndex = ScenePickerNavigation.NextIndex(_visibleScenes, -1, 1);
            _filterDirty = false;
            _scrollPosition = Vector2.zero;
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                var nextScope = (SceneScope)GUILayout.Toolbar((int)_scope, ScopeLabels);
                if (nextScope != _scope)
                {
                    _scope = nextScope;
                    InvalidateScenes();
                }
                GUILayout.Space(12f);
            }
            GUILayout.Space(6f);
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

        private bool HandleKeyboard()
        {
            var input = Event.current;
            if (input.type != EventType.KeyDown || input.control || input.command)
                return false;

            if (input.keyCode == KeyCode.Escape)
            {
                input.Use();
                if (_searchText.Length == 0)
                {
                    HostWindow.Close();
                    return true;
                }
                _searchText = string.Empty;
                _filterDirty = true;
                _focusSearch = true;
            }
            else if (input.keyCode == KeyCode.DownArrow || input.keyCode == KeyCode.UpArrow)
            {
                _keyboardIndex = ScenePickerNavigation.NextIndex(_visibleScenes, _keyboardIndex,
                    input.keyCode == KeyCode.DownArrow ? 1 : -1);
                var top = _keyboardIndex * (RowHeight + RowSpacing);
                if (_keyboardIndex >= 0)
                    _scrollPosition.y = Mathf.Clamp(_scrollPosition.y, Mathf.Max(0f, top + RowHeight - _listViewportHeight), top);
                input.Use();
                HostWindow.Repaint();
            }
            else if (input.keyCode == KeyCode.Return || input.keyCode == KeyCode.KeypadEnter)
            {
                input.Use();
                if (_scenesDirty || _filterDirty || _keyboardIndex < 0 || _keyboardIndex >= _visibleScenes.Count)
                    return false;

                var scene = _visibleScenes[_keyboardIndex];
                if (scene.IsMissing)
                    return false;

                if (input.alt || input.shift)
                {
                    if (SceneActions.TryOpen(scene.Path, input.alt))
                    {
                        if (!input.alt)
                        {
                            HostWindow.Close();
                            return true;
                        }
                        InvalidateScenes();
                    }
                }
                else if (RapidoPlayEditor.TrySelectScene(scene.Path))
                {
                    HostWindow.Close();
                    return true;
                }
            }
            return false;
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
                GUILayout.Label("Name: select  ·  scene icon: open  ·  +: open additively", EditorStyles.centeredGreyMiniLabel);
                GUILayout.Space(12f);
            }

            GUILayout.Space(8f);
        }

        private void DrawSceneList()
        {
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
            var selectedScenePath = RapidoPlayEditor.SelectedScenePath;

            for (var index = 0; index < _visibleScenes.Count; index++)
            {
                DrawSceneRow(_visibleScenes[index], selectedScenePath, index);
                GUILayout.Space(RowSpacing);
            }

            GUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
                _listViewportHeight = GUILayoutUtility.GetLastRect().height;
        }

        private void DrawSceneRow(SceneEntry scene, string selectedScenePath, int index)
        {
            var rowRect = GUILayoutUtility.GetRect(0f, RowHeight, GUILayout.ExpandWidth(true));
            rowRect.x += 8f;
            rowRect.width -= 16f;

            var isCurrent = string.Equals(_currentScenePath, scene.Path, StringComparison.Ordinal);
            var isOpen = _openScenePaths.Contains(scene.Path);
            var isSelected = string.Equals(selectedScenePath, scene.Path, StringComparison.Ordinal);
            var isHovered = rowRect.Contains(Event.current.mousePosition);
            DrawRowBackground(rowRect, isCurrent, isSelected, isHovered);
            if (index == _keyboardIndex)
                DrawKeyboardOutline(rowRect);

            var favoriteRect = new Rect(rowRect.x + 4f, rowRect.y + 7f, 24f, 24f);
            var iconRect = new Rect(favoriteRect.xMax + 2f, rowRect.y + 7f, 24f, 24f);
            var additiveRect = new Rect(iconRect.xMax + 2f, rowRect.y + 7f, 24f, 24f);
            var indexRect = new Rect(additiveRect.xMax + 2f, rowRect.y, 26f, RowHeight);
            const float statusWidth = 90f;
            var statusRect = new Rect(rowRect.xMax - statusWidth - 8f, rowRect.y, statusWidth, RowHeight);
            var contentRect = new Rect(indexRect.xMax + 4f, rowRect.y + 4f, statusRect.x - indexRect.xMax - 8f, RowHeight - 8f);
            var nameRect = new Rect(contentRect.x, contentRect.y, contentRect.width, 16f);
            var pathRect = new Rect(contentRect.x, contentRect.y + 14f, contentRect.width, 15f);

            var isFavorite = _favorites.Contains(scene.Guid);
            using (new EditorGUI.DisabledScope(scene.IsMissing && !isFavorite))
            {
                var favoriteContent = new GUIContent(isFavorite ? "★" : "☆", isFavorite ? "Remove from favorites" : "Add to favorites");
                if (GUI.Button(favoriteRect, favoriteContent, EditorStyles.miniButton))
                    _favorites.SetFavorite(scene.Guid, !isFavorite);
            }

            using (new EditorGUI.DisabledScope(scene.IsMissing))
            {
                using (new EditorGUI.DisabledScope(!SceneActions.CanOpen))
                {
                    var tooltip = SceneActions.CanOpen ? "Open scene (Shift+Enter)" : "Stop Play Mode and wait for the Editor to finish before opening a scene";
                    if (GUI.Button(iconRect, new GUIContent(_sceneIcon, tooltip), GUIStyle.none))
                        OpenScene(scene.Path, false);
                    using (new EditorGUI.DisabledScope(isOpen))
                    {
                        if (GUI.Button(additiveRect, new GUIContent("+", isOpen ? "Scene is already open" : "Open additively, keeping open scenes and active scene (Alt+Enter)"), EditorStyles.miniButton))
                            OpenScene(scene.Path, true);
                    }
                }

                if (GUI.Button(contentRect, GUIContent.none, GUIStyle.none))
                {
                    if (RapidoPlayEditor.TrySelectScene(scene.Path))
                        HostWindow.Close();
                }
            }

            GUI.Label(indexRect, new GUIContent(scene.BuildIndex >= 0 ? scene.BuildIndex.ToString() : "—",
                scene.BuildIndex >= 0 ? "Build index in the active profile" : "Not enabled in the active Build Profile; available in the Editor"), _indexStyle);
            GUI.Label(nameRect, new GUIContent(scene.Name, scene.Path), _sceneNameStyle);
            GUI.Label(pathRect, new GUIContent(scene.Directory, scene.Path), _scenePathStyle);
            DrawStatus(statusRect, scene.IsMissing, isCurrent, isSelected, isOpen);
        }

        private static void DrawKeyboardOutline(Rect rect)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            var color = EditorGUIUtility.isProSkin ? new Color(0.35f, 0.7f, 1f) : new Color(0.1f, 0.35f, 0.7f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), color);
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

        private void DrawStatus(Rect rect, bool isMissing, bool isCurrent, bool isSelected, bool isOpen)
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
                GUI.Label(rect, "ACTIVE · PLAY", _statusStyle);
            }
            else if (isSelected)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.88f, 0.65f, 0.32f)
                    : new Color(0.58f, 0.36f, 0.08f);
                GUI.Label(rect, isOpen ? "OPEN · PLAY" : "PLAY", _statusStyle);
            }
            else if (isOpen)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(0.48f, 0.70f, 0.82f)
                    : new Color(0.20f, 0.43f, 0.55f);
                GUI.Label(rect, isCurrent ? "ACTIVE" : "OPEN", _statusStyle);
            }

            GUI.contentColor = previousColor;
        }

        private void DrawEmptyState()
        {
            GUILayout.FlexibleSpace();
            var title = _cachedScope == SceneScope.Recent ? "No recent scenes"
                : _cachedScope == SceneScope.AllProject ? "No scenes in Assets" : "No enabled scenes";
            GUILayout.Label(title, _titleStyle, GUILayout.ExpandWidth(true));
            GUILayout.Label(
                _cachedScope == SceneScope.Recent ? "Select, open, or play a scene with RapidoPlay to see it here."
                    : "Use All Scenes to find scenes in Assets, or add scenes to the active Build Profile.",
                EditorStyles.wordWrappedMiniLabel,
                GUILayout.ExpandWidth(true));
            GUILayout.FlexibleSpace();
        }

        private void DrawNoMatchesState()
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label(_favoritesOnly ? "No matching favorites" : "No matching scenes", _titleStyle);
            GUILayout.Label(
                _favoritesOnly ? "Turn off Favorites to see this list and star the scenes you use often." : "Try part of a scene name or folder path.",
                EditorStyles.wordWrappedMiniLabel);
            GUILayout.FlexibleSpace();
        }

        private void DrawFooter()
        {
            var lineRect = EditorGUILayout.GetControlRect(false, 1f);
            EditorGUI.DrawRect(lineRect, EditorGUIUtility.isProSkin
                ? new Color(0.32f, 0.32f, 0.32f)
                : new Color(0.68f, 0.68f, 0.68f));

            GUILayout.Space(6f);
            GUILayout.Label("↑ / ↓ navigate  ·  Enter select  ·  Shift+Enter open  ·  Alt+Enter add", EditorStyles.centeredGreyMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                if (GUILayout.Button("Open Build Profiles…", GUILayout.Height(28f)))
                    RapidoPlayEditor.OpenBuildProfiles();
                using (new EditorGUI.DisabledScope(_cachedScope != SceneScope.Recent || RapidoPlayEditor.History.Guids.Count == 0))
                {
                    if (GUILayout.Button("Clear Recent", GUILayout.Width(100f), GUILayout.Height(28f)))
                        RapidoPlayEditor.History.Clear();
                }
                GUILayout.Space(8f);
            }
            GUILayout.Space(8f);
        }

        private void OpenScene(string path, bool additive)
        {
            if (!SceneActions.TryOpen(path, additive))
                return;
            if (additive)
                InvalidateScenes();
            else
                HostWindow.Close();
        }
    }
}
