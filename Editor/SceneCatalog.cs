namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;

    internal enum SceneScope { BuildProfile, AllProject, Recent }

    internal readonly struct SceneEntry
    {
        internal SceneEntry(string guid, string path, int buildIndex, bool isMissing)
        {
            Guid = guid;
            Path = path ?? string.Empty;
            BuildIndex = buildIndex;
            IsMissing = isMissing;
            Name = System.IO.Path.GetFileNameWithoutExtension(Path);
            Directory = string.IsNullOrEmpty(Path) ? string.Empty
                : (System.IO.Path.GetDirectoryName(Path) ?? string.Empty).Replace('\\', '/');
        }

        internal string Guid { get; }
        internal string Path { get; }
        internal string Name { get; }
        internal string Directory { get; }
        internal int BuildIndex { get; }
        internal bool IsMissing { get; }

        // A cached path may now belong to a different scene, even during a single click.
        internal string ResolvePath() => IsMissing ? string.Empty : SceneCatalog.ResolvePath(Guid);
    }

    internal static class SceneCatalog
    {
        internal static string ResolvePath(string guid)
        {
            if (string.IsNullOrEmpty(guid))
                return string.Empty;
            // Unity may still return the last known path of a deleted asset.
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return !string.IsNullOrEmpty(path) && string.Equals(guid,
                AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets),
                StringComparison.OrdinalIgnoreCase) ? path : string.Empty;
        }

        internal static bool MatchesSearch(string path, string query) =>
            path.IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

        internal static List<SceneEntry> Load(SceneScope scope, IReadOnlyList<string> recentGuids)
        {
            var entries = new List<SceneEntry>();
            var buildIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var buildIndex = 0;
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled)
                    continue;

                var guid = scene.guid.ToString();
                if (!buildIndices.ContainsKey(guid))
                    buildIndices.Add(guid, buildIndex);
                if (scope == SceneScope.BuildProfile)
                {
                    var path = ResolvePath(guid);
                    var missing = string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null;
                    entries.Add(new SceneEntry(guid, missing ? scene.path : path, buildIndex, missing));
                }
                buildIndex++;
            }

            if (scope == SceneScope.BuildProfile)
                return entries;

            // Only Assets: package samples are not part of the project's scene browser.
            IEnumerable<string> guids = scope == SceneScope.Recent
                ? recentGuids
                : AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            foreach (var guid in guids)
            {
                var path = ResolvePath(guid);
                if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    continue;

                entries.Add(new SceneEntry(guid, path, buildIndices.TryGetValue(guid, out var index) ? index : -1, false));
            }

            if (scope == SceneScope.AllProject)
                entries.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path));
            return entries;
        }

        internal static List<SceneEntry> Filter(IReadOnlyList<SceneEntry> entries, string query,
            bool favoritesOnly, SceneFavorites favorites, bool keepRecentOrder)
        {
            var result = new List<SceneEntry>();
            // Two stable passes keep source order within groups without changing build indices.
            for (var pass = 0; pass < (keepRecentOrder ? 1 : 2); pass++)
            {
                foreach (var scene in entries)
                {
                    var favorite = favorites.Contains(scene.Guid);
                    if ((!keepRecentOrder && favorite != (pass == 0)) || (favoritesOnly && !favorite))
                        continue;
                    if (MatchesSearch(scene.Path, query))
                        result.Add(scene);
                }
            }
            return result;
        }
    }
}
