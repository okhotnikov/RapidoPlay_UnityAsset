namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using static ScenePickerUI;

    public sealed class ScenePopupContent : PopupWindowContent
    {
        private const float WindowWidth = 720f;
        private const float WindowHeight = 612f;
        private const float HeaderHeight = 104f;
        private const float FooterHeight = 88f;
        private const float Margin = 16f;
        private const string SearchControlName = "RapidoPlay.SceneSearch";

        private static readonly string[] ScopeLabels = { "Build Profile", "All Scenes", "Recent" };
        private static readonly GUIContent ClearSearch = new("×", "Clear search (Esc)");
        private static readonly GUIContent ShowFavorites = new("☆  Favorites only", "Show only saved scenes in this list");
        private static readonly GUIContent AllFavorites = new("★  Favorites only", "Show all scenes in this list");
        private static readonly GUIContent Profiles = new("Build Profiles…");
        private static readonly GUIContent ClearHistory = new("Clear Recent");
        private static readonly GUIContent ClearFilters = new("Clear filters");
        private List<SceneEntry> _cachedScenes = new();
        private List<SceneEntry> _visibleScenes = new();
        private readonly EditorWindow _hostWindow;
        private EditorWindow HostWindow => _hostWindow != null ? _hostWindow : editorWindow;
        private readonly HashSet<string> _openScenePaths = new(StringComparer.Ordinal);

        private Vector2 _scrollPosition;
        private ScenePickerRow _row;
        private GUIStyle _searchStyle;
        private GUIStyle _countStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _activeTabStyle;
        private Texture _unityLogo;
        private ScenePickerUI _ui;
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
            {
                HostWindow.wantsMouseMove = true;
                HostWindow.wantsMouseEnterLeaveWindow = true;
            }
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

            var type = Event.current.type;
            if (type == EventType.MouseLeaveWindow)
                _ui.PointerInside = false;
            else if (type == EventType.MouseEnterWindow || type == EventType.MouseMove)
                _ui.PointerInside = true;
            if (type == EventType.Repaint)
                _ui.Motion.BeginFrame(EditorApplication.timeSinceStartup, (int)_scope);
            Fill(rect, Surface);
            DrawHeader(rect);
            var selected = RapidoPlayEditor.SelectedScenePath;
            if (_visibleScenes.Count == 0)
                DrawEmptyState(viewport);
            else if (DrawSceneList(viewport, selected))
                return;
            DrawFooter(rect, selected);

            if (_scenesDirty || _filterDirty || type == EventType.MouseMove || type == EventType.MouseLeaveWindow
                || (type == EventType.Repaint && _ui.Motion.Animating))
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
            _ui = new ScenePickerUI();
            _row = new ScenePickerRow(_ui);
            _searchStyle = new GUIStyle(_ui.Body)
            {
                fontSize = 14, padding = new RectOffset(36, 8, 0, 0), clipping = TextClipping.Clip
            };
            _countStyle = Label(12, Secondary, false, TextAnchor.MiddleRight);
            _tabStyle = Label(13, Secondary, true, TextAnchor.MiddleCenter);
            _activeTabStyle = Label(13, Accent, true, TextAnchor.MiddleCenter);
            _unityLogo = EditorGUIUtility.IconContent("UnityLogo").image;
        }

        private void DrawHeader(Rect rect)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, HeaderHeight), Panel);
            var search = new Rect(rect.x + Margin, rect.y + 14, rect.width - 2 * Margin - 168, 38);
            var clear = new Rect(search.xMax - 35, search.y + 3, 32, 32);
            var hasQuery = _searchText.Length > 0;
            Fill(search, Surface, 7);
            Fill(search, GUI.GetNameOfFocusedControl() == SearchControlName ? Accent : Border, 7, 1);
            if (Event.current.type == EventType.Repaint)
            {
                var lens = new Rect(search.x + 12, search.y + 11, 13, 13);
                Fill(lens, Secondary, 6.5f, 1.6f);
                var matrix = GUI.matrix;
                var handle = new Rect(lens.xMax - 2, lens.yMax - 3, 6, 2);
                GUIUtility.RotateAroundPivot(45, new Vector2(handle.x, handle.center.y));
                Fill(handle, Secondary, 1);
                GUI.matrix = matrix;
            }
            var field = search;
            if (hasQuery)
                field.xMax = clear.x;
            GUI.SetNextControlName(SearchControlName);
            var query = EditorGUI.TextField(field, _searchText, _searchStyle);
            if (query.Length == 0 && Event.current.type == EventType.Repaint)
                GUI.Label(new Rect(field.x + 36, field.y, field.width - 42, field.height), "Search scenes by name or path", _ui.Caption);

            using (new EditorGUI.DisabledScope(!hasQuery))
            {
                if (GUI.Button(clear, GUIContent.none, GUIStyle.none))
                {
                    query = string.Empty;
                    _focusSearch = true;
                }
                if (hasQuery)
                    GUI.Label(clear, ClearSearch, _ui.Hover(clear, 1) > 0 ? _activeTabStyle : _tabStyle);
            }
            var favoriteRect = new Rect(search.xMax + 12, search.y, 156, 38);
            var toggle = _ui.Button(favoriteRect, 2, _favoritesOnly ? AllFavorites : ShowFavorites, _favoritesOnly);
            if (query != _searchText || toggle)
            {
                _searchText = query;
                if (toggle)
                    _favoritesOnly = !_favoritesOnly;
                _resetTarget = _filterDirty = true;
            }
            if (_focusSearch && Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(SearchControlName);
                _focusSearch = false;
            }

            var tab = new Rect(search.x, rect.y + 60, 120, 44);
            Fill(new Rect(rect.x, tab.yMax - 1, rect.width, 1), Border);
            for (var i = 0; i < ScopeLabels.Length; i++)
            {
                tab.x = search.x + i * tab.width;
                if (GUI.Button(tab, GUIContent.none, GUIStyle.none) && i != (int)_scope)
                {
                    _scope = (SceneScope)i;
                    InvalidateScenes();
                }
                var hover = _ui.Hover(tab, 3 + i);
                Fill(new Rect(tab.x + 2, tab.y, tab.width - 4, 38), Color.Lerp(Panel, Accent, hover * 0.08f), 6);
                GUI.Label(tab, ScopeLabels[i], i == (int)_scope ? _activeTabStyle : _tabStyle);
            }
            Fill(new Rect(search.x + tab.width * _ui.Motion.TabPosition, tab.yMax - 3, tab.width, 3), Accent, 1);
            var count = _visibleScenes.Count == _cachedScenes.Count
                ? (_visibleScenes.Count == 1 ? "1 scene" : $"{_visibleScenes.Count} scenes")
                : $"{_visibleScenes.Count} of {_cachedScenes.Count}";
            GUI.Label(new Rect(tab.xMax, tab.y, favoriteRect.xMax - tab.xMax, tab.height), count, _countStyle);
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
            var pointerInside = _ui.PointerInside;
            _ui.PointerInside &= viewport.Contains(Event.current.mousePosition);
            _scrollPosition = GUI.BeginScrollView(viewport, _scrollPosition, new Rect(0, 0, width, height));
            try
            {
                // Only paint visible rows during transitions. Keep the complete control order
                // for input so scrolling during a press cannot redirect the release.
                var start = 0;
                var end = _visibleScenes.Count;
                if (Event.current.type == EventType.Repaint)
                {
                    start = Mathf.Max(0, Mathf.FloorToInt(_scrollPosition.y / ScenePickerRow.Height));
                    end = Mathf.Min(end, Mathf.CeilToInt((_scrollPosition.y + viewport.height) / ScenePickerRow.Height));
                }
                for (var i = start; i < end; i++)
                {
                    var scene = _visibleScenes[i];
                    var row = new Rect(6, i * ScenePickerRow.Height, width - 12, ScenePickerRow.Height);
                    var loaded = !scene.IsMissing && _openScenePaths.Contains(scene.Path);
                    var clicked = _row.Draw(row, i, scene, _favorites.Contains(scene.Guid),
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
                _ui.PointerInside = pointerInside;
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
            var filtered = _cachedScenes.Count != 0;
            var title = filtered ? (_favoritesOnly ? "No matching favorites" : "No matching scenes")
                : _cachedScope == SceneScope.Recent ? "No recent scenes"
                : _cachedScope == SceneScope.AllProject ? "No scenes in Assets" : "No enabled scenes";
            var hint = filtered ? "Clear the filters to see all scenes in this list."
                : _cachedScope == SceneScope.Recent ? "Select, open or play a scene with RapidoPlay to see it here."
                : _cachedScope == SceneScope.AllProject ? "Save a scene in the Assets folder to see it here."
                : "Enable scenes in Build Profiles or browse All Scenes.";
            var top = area.center.y - (filtered ? 40 : 22);
            GUI.Label(new Rect(area.x + Margin, top, area.width - 2 * Margin, 20), title, _ui.Title);
            GUI.Label(new Rect(area.x + Margin, top + 22, area.width - 2 * Margin, 20), hint, _ui.Body);
            if (filtered && _ui.Button(new Rect(area.x + Margin, top + 50, 130, 38), 6, ClearFilters, true))
            {
                _searchText = string.Empty;
                _favoritesOnly = false;
                _focusSearch = _resetTarget = _filterDirty = true;
            }
        }

        private void DrawFooter(Rect rect, string selected)
        {
            var y = rect.yMax - FooterHeight;
            Fill(new Rect(rect.x, y, rect.width, FooterHeight), Panel);
            Fill(new Rect(rect.x, y, rect.width, 1), Border);
            var profiles = new Rect(rect.xMax - Margin - 148, y + 12, 148, 38);
            if (_ui.Button(profiles, 7, Profiles))
                RapidoPlayEditor.OpenBuildProfiles();
            var right = profiles.x - 10;
            if (_cachedScope == SceneScope.Recent)
            {
                right -= 116;
                using (new EditorGUI.DisabledScope(RapidoPlayEditor.History.Guids.Count == 0))
                    if (_ui.Button(new Rect(right, profiles.y, 116, 38), 8, ClearHistory))
                        RapidoPlayEditor.History.Clear();
                right -= 10;
            }

            var x = rect.x + Margin;
            if (_unityLogo != null)
                GUI.DrawTexture(new Rect(x, y + 15, 32, 32), _unityLogo, ScaleMode.ScaleToFit);
            var name = string.IsNullOrEmpty(selected) ? "Select a scene" : System.IO.Path.GetFileNameWithoutExtension(selected);
            GUI.Label(new Rect(x + 44, y + 10, right - x - 44, 17), "PLAY TARGET", _ui.Small);
            GUI.Label(new Rect(x + 44, y + 27, right - x - 44, 24), new GUIContent(name, selected), _ui.Title);
            var hint = rect.width < 650
                ? "↑ ↓  Navigate     Enter  Set target     Shift+Enter  Open alone     Alt+Enter  Add"
                : "↑ ↓   Navigate       Enter   Set Play target       Shift+Enter   Open alone       Alt+Enter   Add to open scenes";
            if (!SceneActions.CanOpen)
                hint = "Opening is unavailable during Play Mode, transitions, compilation or import.";
            GUI.Label(new Rect(x, y + 58, rect.width - 2 * Margin, 20), hint, _ui.Caption);
        }
    }
}
