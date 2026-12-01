namespace RapidoPlay
{
    using UnityEditor;
    using UnityEditor.ShortcutManagement;
    using UnityEngine;

    internal static class RapidoPlayCommands
    {
        [MenuItem("Tools/RapidoPlay/Open Scene Picker", false, 0)]
        [Shortcut("RapidoPlay/Open Scene Picker", KeyCode.R, ShortcutModifiers.Alt | ShortcutModifiers.Shift)]
        private static void OpenPicker() => ScenePickerWindow.ShowPicker();

        [MenuItem("Tools/RapidoPlay/Play Selected or Stop", false, 20)]
        [Shortcut("RapidoPlay/Play Selected or Stop")]
        private static void PlaySelected() => RapidoPlayEditor.PlaySelectedScene();

        [MenuItem("Tools/RapidoPlay/Play First or Stop", false, 21)]
        [Shortcut("RapidoPlay/Play First or Stop")]
        private static void PlayFirst() => RapidoPlayEditor.PlayFirstScene();

        [MenuItem("Tools/RapidoPlay/Open Selected Scene", false, 40)]
        [Shortcut("RapidoPlay/Open Selected Scene")]
        private static void OpenSelected() => SceneActions.TryOpen(RapidoPlayEditor.SelectedScenePath, false);

        [MenuItem("Tools/RapidoPlay/Open Selected Additively", false, 41)]
        [Shortcut("RapidoPlay/Open Selected Additively")]
        private static void OpenSelectedAdditively() => SceneActions.TryOpen(RapidoPlayEditor.SelectedScenePath, true);

        [MenuItem("Tools/RapidoPlay/Open Selected Scene", true)]
        [MenuItem("Tools/RapidoPlay/Open Selected Additively", true)]
        private static bool CanOpenSelected() => SceneActions.CanOpen && !string.IsNullOrEmpty(RapidoPlayEditor.SelectedScenePath);
    }
}
