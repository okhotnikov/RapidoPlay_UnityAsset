namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public sealed class ScenePopupContent : PopupWindowContent
    {
        private const float WindowWidth = 600f;
        private const float WindowHeight = 500f;
        private const float RowHeight = 50f;
        private const float RowSpacing = 2f;
        private const string SearchControlName = "RapidoPlay.SceneSearch";

        private static readonly string[] ScopeLabels = { "Build Profile", "All Scenes", "Recent" };
        private static readonly GUIContent AddFavorite = new("☆", "Add to favorites for this project");
        private static readonly GUIContent RemoveFavorite = new("★", "Remove from favorites for this project");
        private static readonly GUIContent OpenAlone = new("Open alone", "Open this scene by itself (Shift+Enter). Unity prompts to save modified scenes.");
        private static readonly GUIContent OpenAlongside = new("Add to open scenes", "Load this scene alongside the others. Keep the active scene and Play Mode target (Alt+Enter).");
        private static readonly GUIContent AlreadyOpen = new("Already open", "This scene is already loaded in the Hierarchy.");
        private List<SceneEntry> _cachedScenes = new();
        private List<SceneEntry> _visibleScenes = new();
        private readonly EditorWindow _hostWindow;
        private EditorWindow HostWindow => _hostWindow != null ? _hostWindow : editorWindow;
        private readonly HashSet<string> _openScenePaths = new(StringComparer.Ordinal);

        private Vector2 _scrollPosition;
        private GUIStyle _titleStyle;
        private GUIStyle _sceneNameStyle;
        private GUIStyle _scenePathStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _starStyle;
        private GUIStyle _favoriteCaption;
        private GUIStyle _openButton;
        private GUIStyle _addButton;
        private GUIStyle _searchStyle;
        private GUIStyle _searchHint;
        private string _currentScenePath;
        private bool _scenesDirty;
        private bool _filterDirty;
        private bool _resetTarget;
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
                // Loading a scene refreshes the catalog. Keep the user's place if their row still matches.
                var keepPosition = !_resetTarget && _cachedScope == _scope;
                CacheScenes();
                FilterScenes(keepPosition);
                _scenesDirty = false;
            }
            else if (_filterDirty)
                FilterScenes(!_resetTarget);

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

        private void FilterScenes(bool keepPosition = false)
        {
            var target = keepPosition && _keyboardIndex >= 0 && _keyboardIndex < _visibleScenes.Count
                ? _visibleScenes[_keyboardIndex].Guid : null;
            _visibleScenes = SceneCatalog.Filter(_cachedScenes, _searchText, _favoritesOnly,
                _favorites, _cachedScope == SceneScope.Recent);
            _filterDirty = false;
            _resetTarget = false;
            var previous = _keyboardIndex;
            _keyboardIndex = ScenePickerNavigation.RestoreIndex(_visibleScenes, target);
            if (_keyboardIndex < 0 || target != _visibleScenes[_keyboardIndex].Guid)
                _scrollPosition = Vector2.zero;
            else if (previous == _keyboardIndex)
                return;
            RevealTarget();
        }

        private void RevealTarget()
        {
            if (_keyboardIndex < 0)
                return;
            var top = _keyboardIndex * (RowHeight + RowSpacing);
            _scrollPosition.y = Mathf.Clamp(_scrollPosition.y, Mathf.Max(0f, top + RowHeight - _listViewportHeight), top);
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                var nextScope = (SceneScope)GUILayout.Toolbar((int)_scope, ScopeLabels, GUILayout.Height(24f));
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
                var searchRect = GUILayoutUtility.GetRect(100f, 24f, GUILayout.ExpandWidth(true));
                GUI.SetNextControlName(SearchControlName);
                _searchText = EditorGUI.TextField(searchRect, _searchText, _searchStyle);
                if (_searchText.Length == 0 && Event.current.type == EventType.Repaint)
                {
                    searchRect.xMin += _searchStyle.padding.left + 3f;
                    GUI.Label(searchRect, "Search by name or path", _searchHint);
                }
                if (GUILayout.Button(new GUIContent("×", "Clear search"), GUILayout.Width(30f), GUILayout.Height(24f)))
                {
                    _searchText = string.Empty;
                    _focusSearch = true;
                    _resetTarget = _filterDirty = true;
                }

                _favoritesOnly = GUILayout.Toggle(_favoritesOnly, "Favorites only", GUI.skin.button, GUILayout.Width(100f), GUILayout.Height(24f));
                if (EditorGUI.EndChangeCheck())
                    _resetTarget = _filterDirty = true;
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
                _resetTarget = _filterDirty = true;
                _focusSearch = true;
            }
            else if (input.keyCode == KeyCode.DownArrow || input.keyCode == KeyCode.UpArrow)
            {
                _keyboardIndex = ScenePickerNavigation.NextIndex(_visibleScenes, _keyboardIndex,
                    input.keyCode == KeyCode.DownArrow ? 1 : -1);
                RevealTarget();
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
                    if (SceneActions.TryOpen(scene.ResolvePath(), input.alt))
                    {
                        if (!input.alt)
                        {
                            HostWindow.Close();
                            return true;
                        }
                        InvalidateScenes();
                    }
                }
                else if (RapidoPlayEditor.TrySelectScene(scene.ResolvePath()))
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
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft
            };
            _sceneNameStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            _scenePathStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            _statusStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleLeft
            };
            _starStyle = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, padding = new RectOffset() };
            _favoriteCaption = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            _openButton = new GUIStyle(EditorStyles.miniButtonLeft) { fixedHeight = 0f, fontSize = 12 };
            _addButton = new GUIStyle(EditorStyles.miniButtonRight) { fixedHeight = 0f, fontSize = 12 };
            _searchStyle = new GUIStyle(EditorStyles.toolbarSearchField) { fixedHeight = 0f, alignment = TextAnchor.MiddleLeft };
            _searchHint = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 12 };
        }

        private void DrawHeader()
        {
            GUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                GUILayout.Label("Scene picker", _titleStyle);
                GUILayout.FlexibleSpace();
                var count = _visibleScenes.Count == _cachedScenes.Count
                    ? $"{_cachedScenes.Count} scenes" : $"{_visibleScenes.Count} of {_cachedScenes.Count} scenes";
                GUILayout.Label(count, EditorStyles.miniLabel);
                GUILayout.Space(12f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                var hint = SceneActions.CanOpen ? "Click a scene name to choose where Play Mode starts."
                    : "Scene opening is unavailable during Play Mode, compilation or asset import.";
                GUILayout.Label(hint, EditorStyles.miniLabel);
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

            var isOpen = !scene.IsMissing && _openScenePaths.Contains(scene.Path);
            var isCurrent = isOpen && string.Equals(_currentScenePath, scene.Path, StringComparison.Ordinal);
            var isSelected = !scene.IsMissing && string.Equals(selectedScenePath, scene.Path, StringComparison.Ordinal);
            DrawRowBackground(rowRect, isSelected);
            if (index == _keyboardIndex)
                DrawKeyboardOutline(rowRect);

            var favoriteRect = new Rect(rowRect.x + 4f, rowRect.y + 3f, 64f, RowHeight - 6f);
            var addRect = new Rect(rowRect.xMax - 136f, rowRect.center.y - 16f, 128f, 32f);
            var openRect = new Rect(addRect.x - 80f, addRect.y, 80f, addRect.height);
            var details = Rect.MinMaxRect(favoriteRect.xMax + 8f, rowRect.y + 4f, openRect.x - 8f, rowRect.yMax - 4f);

            DrawFavorite(favoriteRect, scene);
            using (new EditorGUI.DisabledScope(scene.IsMissing))
            {
                if (GUI.Button(details, GUIContent.none, GUIStyle.none) && RapidoPlayEditor.TrySelectScene(scene.ResolvePath()))
                    HostWindow.Close();

                using (new EditorGUI.DisabledScope(!SceneActions.CanOpen))
                {
                    if (GUI.Button(openRect, OpenAlone, _openButton))
                        OpenScene(scene.ResolvePath(), false);
                    using (new EditorGUI.DisabledScope(isOpen))
                    {
                        if (GUI.Button(addRect, isOpen ? AlreadyOpen : OpenAlongside, _addButton))
                            OpenScene(scene.ResolvePath(), true);
                    }
                }
            }

            var nameRect = new Rect(details.x, details.y, details.width, 22f);
            var name = string.IsNullOrEmpty(scene.Name) ? "Missing scene" : scene.Name;
            GUI.Label(nameRect, new GUIContent(name, scene.Path), _sceneNameStyle);

            var metadata = new Rect(details.x, nameRect.yMax, details.width, 18f);
            var status = scene.IsMissing ? "MISSING"
                : isCurrent ? (isSelected ? "ACTIVE · PLAY" : "ACTIVE")
                : isOpen ? (isSelected ? "OPEN · PLAY" : "OPEN")
                : isSelected ? "PLAY" : null;
            if (status != null)
            {
                var label = new GUIContent(status);
                var width = _statusStyle.CalcSize(label).x;
                GUI.Label(new Rect(metadata.x, metadata.y, width, metadata.height), label, _statusStyle);
                metadata.xMin += width + 6f;
            }

            var indexLabel = scene.BuildIndex >= 0 ? $"#{scene.BuildIndex}" : "—";
            var indexHint = scene.BuildIndex >= 0 ? "Build index in the active profile" : "Outside the active Build Profile";
            GUI.Label(metadata, new GUIContent($"{indexLabel}   {scene.Directory}", $"{indexHint}\n{scene.Path}"), _scenePathStyle);
        }

        private void DrawFavorite(Rect rect, SceneEntry scene)
        {
            var saved = _favorites.Contains(scene.Guid);
            var content = saved ? RemoveFavorite : AddFavorite;
            using (new EditorGUI.DisabledScope(scene.IsMissing && !saved))
            {
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    _favorites.SetFavorite(scene.Guid, !saved);

                var starRect = new Rect(rect.x, rect.y, rect.width, 27f);
                var captionRect = Rect.MinMaxRect(rect.x, starRect.yMax, rect.xMax, rect.yMax);
                var original = GUI.contentColor;
                if (saved)
                    GUI.contentColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.84f, 0.45f) : new Color(0.52f, 0.32f, 0.05f);
                GUI.Label(starRect, content, _starStyle);
                GUI.contentColor = original;
                GUI.Label(captionRect, new GUIContent(saved ? "Favorited" : "Favorite", content.tooltip), _favoriteCaption);
                if (GUI.enabled)
                    EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            }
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

        private static void DrawRowBackground(Rect rect, bool isSelected)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var ink = EditorGUIUtility.isProSkin ? Color.white : Color.black;
            ink.a = rect.Contains(Event.current.mousePosition) ? 0.09f : 0.035f;
            EditorGUI.DrawRect(rect, ink);
            if (isSelected)
                EditorGUI.DrawRect(new Rect(rect.x + 2f, rect.y + 6f, 3f, rect.height - 12f),
                    EditorGUIUtility.isProSkin ? new Color(0.40f, 0.75f, 1f) : new Color(0.10f, 0.35f, 0.62f));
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
                _favoritesOnly ? "Turn off Favorites only, then click Favorite on a scene." : "Try part of a scene name or folder path.",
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
            GUILayout.Label("↑ / ↓  Navigate     Enter  Select     Shift+Enter  Open alone     Alt+Enter  Add to open scenes", EditorStyles.centeredGreyMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                if (GUILayout.Button("Open Build Profiles…", GUILayout.Width(142f), GUILayout.Height(24f)))
                    RapidoPlayEditor.OpenBuildProfiles();
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_cachedScope != SceneScope.Recent || RapidoPlayEditor.History.Guids.Count == 0))
                {
                    if (GUILayout.Button("Clear Recent", GUILayout.Width(100f), GUILayout.Height(24f)))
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
