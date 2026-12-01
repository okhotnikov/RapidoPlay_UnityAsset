namespace RapidoPlay
{
    using UnityEditor;
    using UnityEngine;

    // Keyboard commands have no toolbar GUI rect. A utility window shares the same picker.
    internal sealed class ScenePickerWindow : EditorWindow
    {
        private ScenePopupContent _content;

        internal static void ShowPicker()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            GetWindow<ScenePickerWindow>(true, "RapidoPlay", true).Focus();
        }

        private void OnEnable()
        {
            _content = new ScenePopupContent(this);
            minSize = _content.GetWindowSize();
            maxSize = minSize;
            wantsMouseMove = true;
            _content.OnOpen();
        }

        private void OnDisable()
        {
            _content?.OnClose();
            _content = null;
        }

        private void OnGUI() => _content?.OnGUI(new Rect(Vector2.zero, position.size));
    }
}
