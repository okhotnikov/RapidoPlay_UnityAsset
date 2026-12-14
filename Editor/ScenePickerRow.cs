namespace RapidoPlay
{
    using UnityEditor;
    using UnityEngine;
    using static ScenePickerUI;

    internal enum SceneRowAction { None, Favorite, Select, Open, Add }

    internal sealed class ScenePickerRow
    {
        internal const float Height = 60f;
        private readonly GUIContent _openAlone = new(" Open alone", EditorGUIUtility.IconContent("SceneAsset Icon").image,
            "Open only this scene (Shift+Enter). Unity prompts to save changes.");
        private static readonly GUIContent OpenAlongside = new("+  Add to open scenes", "Keep the active scene and Play target (Alt+Enter).");
        private static readonly GUIContent AlreadyOpen = new("Already open", "This scene is loaded in the Hierarchy.");
        private static readonly GUIContent AddStar = new("☆", "Add to favorites");
        private static readonly GUIContent RemoveStar = new("★", "Remove from favorites");
        private readonly GUIStyle _star = Label(23, Secondary, false, TextAnchor.MiddleCenter);
        private readonly GUIStyle _saved = Label(23, Gold, false, TextAnchor.MiddleCenter);
        private readonly GUIStyle _caption = Label(10, Secondary, false, TextAnchor.MiddleCenter);
        private readonly GUIStyle _status = Label(11, Secondary, true, TextAnchor.MiddleCenter);
        private readonly GUIStyle _play = Label(11, Accent, true, TextAnchor.MiddleCenter);
        private readonly GUIStyle _active = Label(11, Success, true, TextAnchor.MiddleCenter);
        private readonly ScenePickerUI _ui;

        internal ScenePickerRow(ScenePickerUI ui) => _ui = ui;

        internal SceneRowAction Draw(Rect row, int index, SceneEntry scene, bool favorite, bool active, bool loaded,
            bool selected, bool focused, bool canOpen)
        {
            var id = 100 + index * 4;
            var star = new Rect(row.x + 4, row.y + 4, 60, Height - 8);
            var add = new Rect(row.xMax - 178, row.y + 11, 166, 38);
            var open = new Rect(add.x - 128, add.y, 120, add.height);
            var details = Rect.MinMaxRect(star.xMax + 8, row.y + 3, open.x - 12, row.yMax - 3);

            var hover = scene.IsMissing ? 0 : _ui.Hover(details, id);
            DrawBackground(row, selected, focused, hover);
            var action = DrawFavorite(star, id + 1, scene, favorite) ? SceneRowAction.Favorite : SceneRowAction.None;
            using (new EditorGUI.DisabledScope(scene.IsMissing))
            {
                if (GUI.Button(details, GUIContent.none, GUIStyle.none))
                    action = SceneRowAction.Select;
                using (new EditorGUI.DisabledScope(!canOpen))
                {
                    if (_ui.Button(open, id + 2, _openAlone))
                        action = SceneRowAction.Open;
                    using (new EditorGUI.DisabledScope(loaded))
                        if (_ui.Button(add, id + 3, loaded ? AlreadyOpen : OpenAlongside, true))
                            action = SceneRowAction.Add;
                }
            }
            if (Event.current.type == EventType.Repaint)
                DrawDetails(details, scene, active, loaded, selected);
            return action;
        }

        private void DrawDetails(Rect rect, SceneEntry scene, bool active, bool loaded, bool selected)
        {
            var name = new Rect(rect.x, rect.y + 5, rect.width, 24);
            var path = new Rect(rect.x, name.yMax, rect.width, 20);
            var status = scene.IsMissing ? "MISSING" : active ? "ACTIVE" : loaded ? "OPEN" : "";
            if (selected)
                status = status.Length == 0 ? "PLAY" : status + " · PLAY";
            if (status.Length > 0)
            {
                var width = selected && loaded ? 98 : scene.IsMissing || active ? 64 : 48;
                var style = selected ? _play : active ? _active : _status;
                var compact = rect.width < 210;
                var badge = new Rect(rect.xMax - width, compact ? path.y : name.y + 2, width, 20);
                var tint = style.normal.textColor;
                tint.a = 0.12f;
                Fill(badge, tint, 4);
                GUI.Label(badge, status, style);
                if (compact)
                    path.xMax = badge.x - 4;
                else
                    name.xMax = badge.x - 6;
            }

            var title = string.IsNullOrEmpty(scene.Name) ? "Missing scene" : scene.Name;
            var hint = scene.IsMissing ? scene.Path : $"Set Play target (Enter)\n{scene.Path}";
            GUI.Label(name, new GUIContent(title, hint), _ui.Title);
            var index = scene.BuildIndex >= 0 ? $"#{scene.BuildIndex}" : "—";
            var indexHint = scene.BuildIndex >= 0 ? "Build index" : "Outside the active Build Profile";
            GUI.Label(path, new GUIContent($"{index}    {scene.Directory}", $"{indexHint}\n{scene.Path}"), _ui.Caption);
        }

        private bool DrawFavorite(Rect rect, int id, SceneEntry scene, bool saved)
        {
            using (new EditorGUI.DisabledScope(scene.IsMissing && !saved))
            {
                var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
                if (Event.current.type != EventType.Repaint)
                    return clicked;
                var hover = _ui.Hover(rect, id);
                if (hover > 0)
                    Fill(rect, new Color(Gold.r, Gold.g, Gold.b, 0.1f * hover), 7);
                var glyph = saved ? _saved : _star;
                glyph.fontSize = 23 + Mathf.RoundToInt(hover * 4);
                GUI.Label(new Rect(rect.x, rect.y + 1, rect.width, 31), saved ? RemoveStar : AddStar, glyph);
                GUI.Label(new Rect(rect.x, rect.y + 31, rect.width, 16), saved ? "Favorited" : "Favorite", _caption);
                return clicked;
            }
        }

        private static void DrawBackground(Rect row, bool selected, bool focused, float hover)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var fill = Color.Lerp(Surface, Accent, (selected ? 0.13f : 0f) + hover * 0.08f);
            Fill(row, fill);
            Fill(new Rect(row.x + 12, row.yMax - 1, row.width - 24, 1), Border);
            if (selected)
                Fill(new Rect(row.x, row.y + 7, 4, row.height - 14), Accent, 2);
            if (focused)
                Fill(new Rect(row.x, row.y, row.width, row.height - 1), Accent, 7, 1);
        }
    }
}
