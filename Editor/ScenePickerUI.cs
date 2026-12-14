namespace RapidoPlay
{
    using UnityEditor;
    using UnityEngine;

    // One short transition per picker. Rows don't subscribe to the editor update loop.
    internal sealed class ScenePickerMotion
    {
        private const double Duration = 0.16;
        private int _hovered;
        private int _outgoing;
        private float _outgoingStrength;
        private double _hoverStart;
        private double _tabStart;
        private float _tabFrom;
        private int _tab;
        private double _now;

        internal bool Animating { get; private set; }
        internal float TabPosition { get; private set; }

        internal void BeginFrame(double now, int tab)
        {
            _now = now;
            if (tab != _tab)
            {
                _tabFrom = TabPosition;
                _tab = tab;
                _tabStart = now;
            }
            TabPosition = Mathf.Lerp(_tabFrom, _tab, Progress(_tabStart));
            Animating = TabPosition != _tab;
        }

        internal float Hover(int id, bool inside)
        {
            if (inside && _hovered != id)
                SetHovered(id);
            else if (!inside && _hovered == id)
                SetHovered(0);

            var progress = Progress(_hoverStart);
            if (id == _hovered || id == _outgoing)
                Animating |= progress < 1;
            return id == _hovered ? progress : id == _outgoing ? _outgoingStrength * (1 - progress) : 0;
        }

        private void SetHovered(int id)
        {
            if (_hovered != 0)
            {
                _outgoing = _hovered;
                _outgoingStrength = Progress(_hoverStart);
            }
            _hovered = id;
            _hoverStart = _now;
        }

        private float Progress(double start) => Mathf.SmoothStep(0, 1, (float)((_now - start) / Duration));
    }

    internal sealed class ScenePickerUI
    {
        internal static readonly Color Surface = Theme(0x23262C, 0xF7F8FA);
        internal static readonly Color Panel = Theme(0x2B2F36, 0xE9EDF2);
        internal static readonly Color Border = Theme(0x414650, 0xCBD0D9);
        internal static readonly Color Text = Theme(0xF2F4F8, 0x202732);
        internal static readonly Color Secondary = Theme(0xB0B9C7, 0x505E70);
        internal static readonly Color Accent = Theme(0x81C6FF, 0x145FA6);
        internal static readonly Color Gold = Theme(0xFFCE66, 0x885700);
        internal static readonly Color Success = Theme(0x7BDEB7, 0x146348);
        private static readonly Color ButtonFill = Theme(0x383D46, 0xFFFFFF);
        private static readonly Color ButtonEdge = Theme(0x505763, 0xB9C2CF);

        internal readonly ScenePickerMotion Motion = new();
        internal readonly GUIStyle Body = Label(13, Text);
        internal readonly GUIStyle Title = Label(15, Text, true);
        internal readonly GUIStyle Caption = Label(12, Secondary);
        internal readonly GUIStyle Small = Label(11, Secondary, true);
        private readonly GUIStyle _button = Label(13, Text, true, TextAnchor.MiddleCenter);
        private readonly GUIStyle _link = Label(13, Accent, true, TextAnchor.MiddleCenter);
        private readonly GUIStyle _quiet = Label(13, Secondary, false, TextAnchor.MiddleCenter);
        private int _pressedId;
        internal bool PointerInside = true;

        private static Color Theme(int dark, int light)
        {
            var rgb = EditorGUIUtility.isProSkin ? dark : light;
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        internal static GUIStyle Label(int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            return new GUIStyle(EditorStyles.label)
            {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = anchor, clipping = TextClipping.Ellipsis, padding = new RectOffset(),
                normal = { textColor = color }, hover = { textColor = color }
            };
        }

        internal static void Fill(Rect rect, Color color, float radius = 0, float stroke = 0)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, stroke, radius);
        }

        internal float Hover(Rect rect, int id)
        {
            if (Event.current.type != EventType.Repaint)
                return 0;
            var inside = GUI.enabled && PointerInside && rect.Contains(Event.current.mousePosition);
            if (inside)
                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            return Motion.Hover(id, inside);
        }

        internal bool Button(Rect rect, int id, GUIContent content, bool emphasized = false)
        {
            var mouseDown = Event.current.type == EventType.MouseDown;
            var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (mouseDown && Event.current.type == EventType.Used)
                _pressedId = id;
            if (GUIUtility.hotControl == 0)
                _pressedId = 0;
            if (Event.current.type != EventType.Repaint)
                return clicked;

            var hover = Hover(rect, id);
            var pressed = _pressedId == id && rect.Contains(Event.current.mousePosition);
            var surface = emphasized ? Color.Lerp(Surface, Accent, 0.14f) : ButtonFill;
            if (pressed)
            {
                rect.xMin += 1;
                rect.xMax -= 1;
                rect.yMin += 1;
                rect.yMax -= 1;
            }
            if (GUI.enabled)
            {
                Fill(rect, Color.Lerp(surface, Accent, pressed ? 0.28f : hover * 0.13f), 6);
                Fill(rect, Color.Lerp(emphasized ? Color.Lerp(Border, Accent, 0.4f) : ButtonEdge, Accent, hover), 6, 1);
            }
            else
                Fill(rect, Border, 6, 1);
            var style = !GUI.enabled ? _quiet : emphasized ? _link : _button;
            if (content.image == null)
                GUI.Label(rect, content, style);
            else
            {
                var previous = EditorGUIUtility.GetIconSize();
                try
                {
                    EditorGUIUtility.SetIconSize(new Vector2(22, 22));
                    GUI.Label(rect, content, style);
                }
                finally
                {
                    EditorGUIUtility.SetIconSize(previous);
                }
            }
            return clicked;
        }
    }
}
