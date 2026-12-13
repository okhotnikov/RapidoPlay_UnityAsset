namespace RapidoPlay
{
    using UnityEditor;
    using UnityEngine;

    internal enum SceneRowAction { None, Favorite, Select, Open, Add }

    // Created on first OnGUI, after the editor skin is ready.
    internal sealed class ScenePickerRow
    {
        internal const float Height = 46f;
        private static readonly GUIContent OpenAlone = new("Open alone", "Open only this scene (Shift+Enter). Unity prompts to save changes.");
        private static readonly GUIContent OpenAlongside = new("Add to open scenes", "Keep the active scene and Play target (Alt+Enter).");
        private static readonly GUIContent AlreadyOpen = new("Already open", "This scene is loaded in the Hierarchy.");
        private readonly GUIStyle _name = new(EditorStyles.boldLabel) { clipping = TextClipping.Ellipsis };
        private readonly GUIStyle _path = new(EditorStyles.miniLabel) { clipping = TextClipping.Ellipsis };
        private readonly GUIStyle _status = new(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight };
        private readonly GUIStyle _play = new(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleRight, normal = { textColor = Accent }
        };
        private readonly GUIStyle _caption = new(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        private readonly GUIStyle _star = new(EditorStyles.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 19, padding = new RectOffset()
        };
        private readonly GUIStyle _left = new(EditorStyles.miniButtonLeft) { fixedHeight = 0, fontSize = 12 };
        private readonly GUIStyle _right = new(EditorStyles.miniButtonRight) { fixedHeight = 0, fontSize = 12 };

        private static Color Accent => EditorGUIUtility.isProSkin
            ? new Color(0.45f, 0.75f, 1f) : new Color(0.05f, 0.29f, 0.57f);

        internal static void DrawSeparator(Rect rect)
        {
            var ink = EditorGUIUtility.isProSkin ? Color.white : Color.black;
            ink.a = 0.12f;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), ink);
        }

        internal SceneRowAction Draw(Rect row, SceneEntry scene, bool favorite, bool active, bool loaded,
            bool selected, bool focused, bool canOpen)
        {
            var star = new Rect(row.x + 4, row.y + 3, 64, Height - 6);
            var add = new Rect(row.xMax - 144, row.y + 10, 136, 26);
            var open = new Rect(add.x - 84, add.y, 84, add.height);
            var details = Rect.MinMaxRect(star.xMax + 4, row.y + 3, open.x - 8, row.yMax - 3);

            DrawBackground(row, selected, focused);
            var action = DrawFavorite(star, scene, favorite) ? SceneRowAction.Favorite : SceneRowAction.None;
            using (new EditorGUI.DisabledScope(scene.IsMissing))
            {
                if (GUI.Button(details, GUIContent.none, GUIStyle.none))
                    action = SceneRowAction.Select;
                if (GUI.enabled)
                    EditorGUIUtility.AddCursorRect(details, MouseCursor.Link);

                using (new EditorGUI.DisabledScope(!canOpen))
                {
                    if (GUI.Button(open, OpenAlone, _left))
                        action = SceneRowAction.Open;
                    using (new EditorGUI.DisabledScope(loaded))
                        if (GUI.Button(add, loaded ? AlreadyOpen : OpenAlongside, _right))
                            action = SceneRowAction.Add;
                }
            }

            DrawDetails(details, scene, active, loaded, selected);
            return action;
        }

        private void DrawDetails(Rect rect, SceneEntry scene, bool active, bool loaded, bool selected)
        {
            var name = new Rect(rect.x, rect.y, rect.width, 21);
            var status = scene.IsMissing ? "MISSING" : active ? "ACTIVE" : loaded ? "OPEN" : "";
            if (selected)
                status = status.Length == 0 ? "PLAY" : status + " · PLAY";
            if (status.Length > 0)
            {
                var label = new GUIContent(status);
                var width = _status.CalcSize(label).x;
                GUI.Label(new Rect(name.xMax - width, name.y, width, name.height), label, selected ? _play : _status);
                name.xMax -= width + 8;
            }

            var title = string.IsNullOrEmpty(scene.Name) ? "Missing scene" : scene.Name;
            var hint = scene.IsMissing ? scene.Path : $"Set Play target (Enter)\n{scene.Path}";
            GUI.Label(name, new GUIContent(title, hint), _name);
            var index = scene.BuildIndex >= 0 ? $"#{scene.BuildIndex}" : "—";
            var indexHint = scene.BuildIndex >= 0 ? "Build index" : "Outside the active Build Profile";
            var path = new Rect(rect.x, name.yMax, rect.width, 17);
            GUI.Label(path, new GUIContent($"{index}   {scene.Directory}", $"{indexHint}\n{scene.Path}"), _path);
        }

        private bool DrawFavorite(Rect rect, SceneEntry scene, bool saved)
        {
            using (new EditorGUI.DisabledScope(scene.IsMissing && !saved))
            {
                var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
                var hint = saved ? "Remove from favorites" : "Add to favorites";
                var original = GUI.contentColor;
                if (saved)
                    GUI.contentColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.84f, 0.45f) : new Color(0.52f, 0.32f, 0.05f);
                GUI.Label(new Rect(rect.x, rect.y, rect.width, 24), new GUIContent(saved ? "★" : "☆", hint), _star);
                GUI.contentColor = original;
                GUI.Label(new Rect(rect.x, rect.y + 23, rect.width, 16), new GUIContent(saved ? "Favorited" : "Favorite", hint), _caption);
                if (GUI.enabled)
                    EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
                return clicked;
            }
        }

        private static void DrawBackground(Rect row, bool selected, bool focused)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var fill = selected ? Accent : EditorGUIUtility.isProSkin ? Color.white : Color.black;
            fill.a = (selected ? 0.1f : 0f) + (row.Contains(Event.current.mousePosition) ? 0.07f : 0f);
            EditorGUI.DrawRect(row, fill);
            DrawSeparator(row);
            if (selected)
                EditorGUI.DrawRect(new Rect(row.x, row.y + 4, 3, row.height - 8), Accent);
            if (!focused)
                return;

            EditorGUI.DrawRect(new Rect(row.x, row.y, row.width, 1), Accent);
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1, row.width, 1), Accent);
            EditorGUI.DrawRect(new Rect(row.x, row.y, 1, row.height), Accent);
            EditorGUI.DrawRect(new Rect(row.xMax - 1, row.y, 1, row.height), Accent);
        }
    }
}
