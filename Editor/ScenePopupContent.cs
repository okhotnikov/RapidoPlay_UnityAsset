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
        private const float HeaderHeight = 72f;
        private const float FooterHeight = 60f;
        private const float Margin = 12f;
        private const string SearchControlName = "RapidoPlay.SceneSearch";

        private static readonly string[] ScopeLabels = { "Build Profile", "All Scenes", "Recent" };
        private static readonly GUIContent ClearSearch = new("×", "Clear search (Esc)");
        private List<SceneEntry> _cachedScenes = new();
        private List<SceneEntry> _visibleScenes = new();
        private readonly EditorWindow _hostWindow;
        private EditorWindow HostWindow => _hostWindow != null ? _hostWindow : editorWindow;
        private readonly HashSet<string> _openScenePaths = new(StringComparer.Ordinal);

        private Vector2 _scrollPosition;
        private ScenePickerRow _row;
        private GUIStyle _searchStyle;
        private GUIStyle _countStyle;
        private GUIStyle _targetStyle;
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
        private float _listViewportHeight = WindowHeight - HeaderHeight - FooterHeight;

        public ScenePopupContent() { }
        internal ScenePopupContent(EditorWindow hostWindow) => _hostWindow = hostWindow;

        public override void OnOpen()
        {
            if (HostWindow != null)
                HostWindow.wantsMouseMove = true;
            _favorites = RapidoPlayEditor.Favorites;
            CacheScenes();
            FilterScenes();
            RefreshOpenScenes();
            EditorBuildSettings.sceneListChanged += InvalidateScenes;
            EditorApplication.projectChanged += InvalidateScenes;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            RapidoPlayEditor.History.Changed += HandleHistoryChanged;
            _favorites.Changed += InvalidateFilter;
        }

        public override void OnClose()
        {
            EditorBuildSettings.sceneListChanged -= InvalidateScenes;
            EditorApplication.projectChanged -= InvalidateScenes;
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            RapidoPlayEditor.History.Changed -= HandleHistoryChanged;
            _favorites.Changed -= InvalidateFilter;
        }

        private void InvalidateScenes()
        {
            _scenesDirty = true;
            HostWindow?.Repaint();
        }

        private void HandleHistoryChanged()
        {
            if (_cachedScope == SceneScope.Recent)
                InvalidateScenes();
            else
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
                // Follow the same asset on refresh, but start at the top for a new query or scope.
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
            var viewport = Rect.MinMaxRect(rect.x, rect.y + HeaderHeight, rect.xMax, rect.yMax - FooterHeight);
            var resized = _listViewportHeight != viewport.height;
            _listViewportHeight = viewport.height;
            RefreshScenesIfNeeded();
            if (resized)
                RevealTarget();
            EnsureStyles();
            if (HandleKeyboard())
                return;

            DrawHeader(rect);
            var selected = RapidoPlayEditor.SelectedScenePath;
            if (_visibleScenes.Count == 0)
                DrawEmptyState(viewport);
            else if (DrawSceneList(viewport, selected))
                return;
            DrawFooter(rect, selected);

            if (_scenesDirty || _filterDirty || Event.current.type == EventType.MouseMove)
                HostWindow?.Repaint();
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
            var top = _keyboardIndex * ScenePickerRow.Height;
            _scrollPosition.y = Mathf.Clamp(_scrollPosition.y, Mathf.Max(0f, top + ScenePickerRow.Height - _listViewportHeight), top);
        }

        private void EnsureStyles()
        {
            if (_row != null)
                return;
            _row = new ScenePickerRow();
            _searchStyle = new GUIStyle(EditorStyles.toolbarSearchField) { fixedHeight = 0, alignment = TextAnchor.MiddleLeft };
            _countStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            _targetStyle = new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Ellipsis };
        }

        private void DrawHeader(Rect rect)
        {
            var search = new Rect(rect.x + Margin, rect.y + 10, rect.width - 2 * Margin - 116, 22);
            var clear = new Rect(search.xMax - 24, search.y, 24, search.height);
            var hasQuery = _searchText.Length > 0;
            if (hasQuery)
                search.xMax = clear.x - 4;
            GUI.SetNextControlName(SearchControlName);
            var query = EditorGUI.TextField(search, _searchText, _searchStyle);
            if (query.Length == 0 && Event.current.type == EventType.Repaint)
            {
                var hint = search;
                hint.xMin += _searchStyle.padding.left;
                GUI.Label(hint, "Search scenes by name or path", EditorStyles.miniLabel);
            }

            using (new EditorGUI.DisabledScope(!hasQuery))
            {
                if (GUI.Button(clear, hasQuery ? ClearSearch : GUIContent.none, hasQuery ? GUI.skin.button : GUIStyle.none))
                {
                    query = string.Empty;
                    _focusSearch = true;
                }
            }
            var favorites = GUI.Toggle(new Rect(clear.xMax + 12, search.y + 2, 104, 18), _favoritesOnly, "Favorites only");
            if (query != _searchText || favorites != _favoritesOnly)
            {
                _searchText = query;
                _favoritesOnly = favorites;
                _resetTarget = _filterDirty = true;
            }
            if (_focusSearch && Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(SearchControlName);
                _focusSearch = false;
            }

            var tabs = new Rect(search.x, rect.y + 40, clear.xMax - search.x, 24);
            var scope = (SceneScope)GUI.Toolbar(tabs, (int)_scope, ScopeLabels);
            if (scope != _scope)
            {
                _scope = scope;
                InvalidateScenes();
            }

            var count = _visibleScenes.Count == _cachedScenes.Count
                ? (_visibleScenes.Count == 1 ? "1 scene" : $"{_visibleScenes.Count} scenes")
                : $"{_visibleScenes.Count} of {_cachedScenes.Count}";
            GUI.Label(new Rect(tabs.xMax + 4, tabs.y, 112, tabs.height), count, _countStyle);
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
                var action = input.alt ? SceneRowAction.Add : input.shift ? SceneRowAction.Open : SceneRowAction.Select;
                input.Use();
                if (_scenesDirty || _filterDirty || _keyboardIndex < 0 || _keyboardIndex >= _visibleScenes.Count)
                    return false;

                return Execute(_visibleScenes[_keyboardIndex], action);
            }
            return false;
        }

        private bool DrawSceneList(Rect viewport, string selected)
        {
            var height = _visibleScenes.Count * ScenePickerRow.Height;
            var width = viewport.width;
            if (height > viewport.height)
                width -= GUI.skin.verticalScrollbar.fixedWidth + GUI.skin.verticalScrollbar.margin.left;
            var action = SceneRowAction.None;
            var target = default(SceneEntry);
            var canOpen = SceneActions.CanOpen;
            _scrollPosition = GUI.BeginScrollView(viewport, _scrollPosition, new Rect(0, 0, width, height));
            try
            {
                for (var i = 0; i < _visibleScenes.Count; i++)
                {
                    var scene = _visibleScenes[i];
                    var row = new Rect(4, i * ScenePickerRow.Height, width - 8, ScenePickerRow.Height);
                    var loaded = !scene.IsMissing && _openScenePaths.Contains(scene.Path);
                    var clicked = _row.Draw(row, scene, _favorites.Contains(scene.Guid),
                        loaded && scene.Path == _currentScenePath, loaded, !scene.IsMissing && scene.Path == selected,
                        i == _keyboardIndex, canOpen);
                    if (clicked == SceneRowAction.None)
                        continue;
                    target = scene;
                    action = clicked;
                }
            }
            finally
            {
                GUI.EndScrollView();
            }
            return action != SceneRowAction.None && Execute(target, action);
        }

        // Finish drawing the scroll view before opening a modal save dialog or closing the host.
        private bool Execute(SceneEntry scene, SceneRowAction action)
        {
            if (action == SceneRowAction.Favorite && _favorites.Contains(scene.Guid))
            {
                _favorites.SetFavorite(scene.Guid, false);
                return false;
            }

            var path = scene.ResolvePath();
            if (string.IsNullOrEmpty(path))
            {
                InvalidateScenes();
                return false;
            }

            switch (action)
            {
                case SceneRowAction.Favorite:
                    _favorites.SetFavorite(scene.Guid, true);
                    return false;
                case SceneRowAction.Select:
                    if (!RapidoPlayEditor.TrySelectScene(path))
                        return false;
                    break;
                case SceneRowAction.Open:
                case SceneRowAction.Add:
                    var additive = action == SceneRowAction.Add;
                    if (!SceneActions.TryOpen(path, additive))
                        return false;
                    if (additive)
                    {
                        RefreshOpenScenes();
                        HostWindow?.Repaint();
                        return false;
                    }
                    break;
                default:
                    return false;
            }
            if (HostWindow != null)
                HostWindow.Close();
            return true;
        }

        private void DrawEmptyState(Rect area)
        {
            ScenePickerRow.DrawSeparator(area);
            var filtered = _cachedScenes.Count != 0;
            var title = filtered ? (_favoritesOnly ? "No matching favorites" : "No matching scenes")
                : _cachedScope == SceneScope.Recent ? "No recent scenes"
                : _cachedScope == SceneScope.AllProject ? "No scenes in Assets" : "No enabled scenes";
            var hint = filtered ? "Clear the filters to see all scenes in this list."
                : _cachedScope == SceneScope.Recent ? "Select, open or play a scene with RapidoPlay to see it here."
                : _cachedScope == SceneScope.AllProject ? "Save a scene in the Assets folder to see it here."
                : "Enable scenes in Build Profiles or browse All Scenes.";
            var top = area.center.y - (filtered ? 40 : 22);
            GUI.Label(new Rect(area.x + Margin, top, area.width - 2 * Margin, 20), title, EditorStyles.boldLabel);
            GUI.Label(new Rect(area.x + Margin, top + 22, area.width - 2 * Margin, 20), hint);
            if (filtered && GUI.Button(new Rect(area.x + Margin, top + 50, 104, 24), "Clear filters"))
            {
                _searchText = string.Empty;
                _favoritesOnly = false;
                _focusSearch = _resetTarget = _filterDirty = true;
            }
        }

        private void DrawFooter(Rect rect, string selected)
        {
            var y = rect.yMax - FooterHeight;
            ScenePickerRow.DrawSeparator(new Rect(rect.x, y, rect.width, 1));
            var profiles = new Rect(rect.xMax - Margin - 124, y + 8, 124, 22);
            if (GUI.Button(profiles, "Build Profiles…"))
                RapidoPlayEditor.OpenBuildProfiles();
            var right = profiles.x - 8;
            if (_cachedScope == SceneScope.Recent)
            {
                right -= 96;
                using (new EditorGUI.DisabledScope(RapidoPlayEditor.History.Guids.Count == 0))
                    if (GUI.Button(new Rect(right, profiles.y, 96, 22), "Clear Recent"))
                        RapidoPlayEditor.History.Clear();
                right -= 8;
            }

            var x = rect.x + Margin;
            GUI.Label(new Rect(x, profiles.y, 68, 22), "Play target", EditorStyles.miniLabel);
            var name = string.IsNullOrEmpty(selected) ? "Click a scene name to select" : System.IO.Path.GetFileNameWithoutExtension(selected);
            GUI.Label(new Rect(x + 68, profiles.y, right - x - 68, 22), new GUIContent(name, selected), _targetStyle);
            var hint = SceneActions.CanOpen
                ? "↑ ↓  Navigate       Enter  Set Play target       Shift+Enter  Open alone       Alt+Enter  Add to open scenes"
                : "Scene opening is unavailable during Play Mode, transitions, compilation or import.";
            GUI.Label(new Rect(x, y + 34, rect.width - 2 * Margin, 20), hint, EditorStyles.miniLabel);
        }
    }
}
