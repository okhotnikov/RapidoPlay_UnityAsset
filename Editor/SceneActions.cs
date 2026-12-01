namespace RapidoPlay
{
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine.SceneManagement;

    internal static class SceneActions
    {
        internal static bool CanOpen => !EditorApplication.isPlayingOrWillChangePlaymode
            && !EditorApplication.isCompiling && !EditorApplication.isUpdating;

        internal static bool TryOpen(string path, bool additive)
        {
            if (!CanOpen || string.IsNullOrEmpty(path))
                return false;

            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (asset == null)
                return false;

            if (!additive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            // Save callbacks can move/delete assets or change Editor state.
            if (!CanOpen || asset == null)
                return false;
            var currentPath = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(currentPath))
                return false;

            var existing = SceneManager.GetSceneByPath(currentPath);
            if (additive && existing.IsValid() && existing.isLoaded)
                return false;

            var previousActive = SceneManager.GetActiveScene();
            var opened = EditorSceneManager.OpenScene(currentPath, additive ? OpenSceneMode.Additive : OpenSceneMode.Single);
            if (!opened.IsValid() || !opened.isLoaded)
                return false;

            if (additive && previousActive.IsValid() && previousActive.isLoaded)
                SceneManager.SetActiveScene(previousActive);

            RapidoPlayEditor.RecordSceneUse(currentPath);
            return true;
        }
    }
}
