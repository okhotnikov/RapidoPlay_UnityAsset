namespace RapidoPlay.Tests
{
    using System;
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;

    public sealed class SceneWorkflowTests
    {
        private const string First = "a123456789abcdef0123456789abcdef";
        private const string Second = "b123456789abcdef0123456789abcdef";
        private const string Third = "c123456789abcdef0123456789abcdef";
        private string _historyKey;
        private string _otherProjectKey;
        private string _favoritesKey;

        [SetUp]
        public void SetUp()
        {
            var suffix = Guid.NewGuid().ToString("N");
            _historyKey = "RapidoPlay.Tests.History." + suffix;
            _otherProjectKey = _historyKey + ".Other";
            _favoritesKey = "RapidoPlay.Tests.Favorites." + suffix;
        }

        [TearDown]
        public void TearDown()
        {
            EditorPrefs.DeleteKey(_historyKey);
            EditorPrefs.DeleteKey(_otherProjectKey);
            EditorPrefs.DeleteKey(_favoritesKey);
        }

        [Test]
        public void RevisitingSceneMovesItToFrontWithoutDuplicatesAndPersists()
        {
            var history = new SceneHistory(_historyKey);
            history.Record(First);
            history.Record(Second);
            history.Record(First.ToUpperInvariant());

            Assert.That(new SceneHistory(_historyKey).Guids, Is.EqualTo(new[] { First, Second }));
        }

        [Test]
        public void HistoryEvictsOnlyTheOldestSceneAtCapacity()
        {
            var history = new SceneHistory(_historyKey);
            var guids = Enumerable.Range(1, SceneHistory.Capacity + 2).Select(i => i.ToString("x32")).ToArray();
            foreach (var guid in guids)
                history.Record(guid);

            Assert.That(new SceneHistory(_historyKey).Guids, Is.EqualTo(guids.Skip(2).Reverse()));
        }

        [Test]
        public void HistoryLoadIgnoresMalformedAndDuplicateEntries()
        {
            EditorPrefs.SetString(_historyKey, "invalid;;" + First + ";" + First.ToUpperInvariant() + ";" + Second);

            Assert.That(new SceneHistory(_historyKey).Guids, Is.EqualTo(new[] { First, Second }));
        }

        [Test]
        public void HistoryLoadCapsAnOversizedPreference()
        {
            var guids = Enumerable.Range(1, 30).Select(i => i.ToString("x32")).ToArray();
            EditorPrefs.SetString(_historyKey, string.Join(";", guids));

            Assert.That(new SceneHistory(_historyKey).Guids, Is.EqualTo(guids.Take(SceneHistory.Capacity)));
        }

        [Test]
        public void HistoryIsProjectScopedAndClearingDoesNotAffectFavorites()
        {
            var history = new SceneHistory(_historyKey);
            history.Record(First);
            new SceneFavorites(_favoritesKey).SetFavorite(First, true);

            Assert.That(new SceneHistory(_otherProjectKey).Guids, Is.Empty);
            history.Clear();
            Assert.That(EditorPrefs.HasKey(_historyKey), Is.False);
            Assert.That(new SceneHistory(_historyKey).Guids, Is.Empty);
            Assert.That(new SceneFavorites(_favoritesKey).Contains(First), Is.True);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Assets/Scene.unity")]
        [TestCase("00000000000000000000000000000000")]
        public void InvalidHistoryGuidDoesNotReplaceExistingEntries(string value)
        {
            var history = new SceneHistory(_historyKey);
            history.Record(First);
            history.Record(value);

            Assert.That(history.Guids, Is.EqualTo(new[] { First }));
        }

        [Test]
        public void ChangedFiresOnlyForHistoryChanges()
        {
            var history = new SceneHistory(_historyKey);
            var changes = 0;
            history.Changed += () => changes++;
            history.Record(First);
            history.Record(First);
            history.Record("invalid");
            history.Clear();
            history.Clear();

            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void FavoriteChangesNotifyAllOpenViewsWithoutNoOpEvents()
        {
            var favorites = new SceneFavorites(_favoritesKey);
            var firstViewChanges = 0;
            var secondViewChanges = 0;
            favorites.Changed += () => firstViewChanges++;
            favorites.Changed += () => secondViewChanges++;
            favorites.SetFavorite(First, true);
            favorites.SetFavorite(Second, true);
            favorites.SetFavorite(First, true);
            favorites.SetFavorite(First, false);
            Assert.That(new SceneFavorites(_favoritesKey).Contains(Second), Is.True);
            favorites.SetFavorite(Second, false);

            Assert.That(firstViewChanges, Is.EqualTo(4));
            Assert.That(secondViewChanges, Is.EqualTo(4));
            Assert.That(EditorPrefs.HasKey(_favoritesKey), Is.False);
        }

        [Test]
        public void FavoritesSortStablyWithoutChangingBuildIndicesOrInput()
        {
            var entries = Entries();
            var favorites = new SceneFavorites(_favoritesKey);
            favorites.SetFavorite(Second, true);
            favorites.SetFavorite(Third, true);

            var result = SceneCatalog.Filter(entries, "", false, favorites, false);

            Assert.That(result.Select(s => s.Guid), Is.EqualTo(new[] { Second, Third, First }));
            Assert.That(result.Select(s => s.BuildIndex), Is.EqualTo(new[] { -1, 1, 0 }));
            Assert.That(entries.Select(s => s.Guid), Is.EqualTo(new[] { First, Second, Third }));
        }

        [Test]
        public void RecentOrderWinsOverFavoriteSorting()
        {
            var favorites = new SceneFavorites(_favoritesKey);
            favorites.SetFavorite(Third, true);

            Assert.That(SceneCatalog.Filter(Entries(), "", false, favorites, true).Select(s => s.Guid),
                Is.EqualTo(new[] { First, Second, Third }));
        }

        [Test]
        public void SearchAndFavoritesComposeAndIncludeScenesOutsideBuildList()
        {
            var favorites = new SceneFavorites(_favoritesKey);
            favorites.SetFavorite(First, true);
            favorites.SetFavorite(Second, true);

            var result = SceneCatalog.Filter(Entries(), "  SANDBOX  ", true, favorites, false);

            Assert.That(result.Select(s => s.Guid), Is.EqualTo(new[] { Second }));
            Assert.That(result[0].BuildIndex, Is.EqualTo(-1));
        }

        [Test]
        public void EmptySearchResultsAreEmptyEvenWithFavorites()
        {
            var favorites = new SceneFavorites(_favoritesKey);
            favorites.SetFavorite(First, true);
            Assert.That(SceneCatalog.Filter(Entries(), "no match", false, favorites, false), Is.Empty);
            Assert.That(SceneCatalog.Filter(Array.Empty<SceneEntry>(), "", false, favorites, true), Is.Empty);
        }

        [TestCase(-1, 1, 0)]
        [TestCase(-1, -1, 2)]
        [TestCase(0, 1, 2)]
        [TestCase(2, 1, 0)]
        [TestCase(0, -1, 2)]
        [TestCase(2, -1, 0)]
        public void KeyboardWrapsAndSkipsMissingScenes(int current, int direction, int expected)
        {
            var entries = new[]
            {
                new SceneEntry(First, "Assets/One.unity", 0, false),
                new SceneEntry(Second, "Assets/Missing.unity", 1, true),
                new SceneEntry(Third, "Assets/Three.unity", 2, false)
            };
            Assert.That(ScenePickerNavigation.NextIndex(entries, current, direction), Is.EqualTo(expected));
        }

        [Test]
        public void KeyboardHasNoTargetForEmptyOrAllMissingLists()
        {
            Assert.That(ScenePickerNavigation.NextIndex(Array.Empty<SceneEntry>(), -1, 1), Is.EqualTo(-1));
            Assert.That(ScenePickerNavigation.NextIndex(new[] { new SceneEntry(First, "", 0, true) }, -1, -1), Is.EqualTo(-1));
        }

        [Test]
        public void KeyboardTargetFollowsTheSceneWhenRowsMove()
        {
            var scenes = Entries();
            Assert.That(ScenePickerNavigation.RestoreIndex(scenes, Third), Is.EqualTo(2));
            Assert.That(ScenePickerNavigation.RestoreIndex(new[] { scenes[1], scenes[2] }, Third), Is.EqualTo(1));
        }

        [Test]
        public void LostKeyboardTargetFallsBackToFirstAvailableScene()
        {
            var scenes = new[] { new SceneEntry(First, "", 0, true), Entries()[1] };
            Assert.That(ScenePickerNavigation.RestoreIndex(scenes, First), Is.EqualTo(1));
            Assert.That(ScenePickerNavigation.RestoreIndex(scenes, Third), Is.EqualTo(1));
            Assert.That(ScenePickerNavigation.RestoreIndex(Array.Empty<SceneEntry>(), First), Is.EqualTo(-1));
        }

        [Test]
        public void CachedEntryResolvesMovedSceneEvenWhenAnotherSceneReusesItsPath()
        {
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/RapidoPlayTest.unity");
            var moved = AssetDatabase.GenerateUniqueAssetPath("Assets/RapidoPlayMoved.unity");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            try
            {
                Assert.That(EditorSceneManager.SaveScene(scene, path, saveAsCopy: true), Is.True);
                var entry = new SceneEntry(AssetDatabase.AssetPathToGUID(path), path, 0, false);
                Assert.That(AssetDatabase.MoveAsset(path, moved), Is.Empty);
                Assert.That(EditorSceneManager.SaveScene(scene, path, saveAsCopy: true), Is.True);
                Assert.That(entry.ResolvePath(), Is.EqualTo(moved));
                Assert.That(AssetDatabase.DeleteAsset(moved), Is.True);
                Assert.That(entry.ResolvePath(), Is.Empty);
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.DeleteAsset(moved);
            }
        }

        private static SceneEntry[] Entries() => new[]
        {
            new SceneEntry(First, "Assets/Scenes/Menu.unity", 0, false),
            new SceneEntry(Second, "Assets/Tests/Sandbox.unity", -1, false),
            new SceneEntry(Third, "Assets/Levels/Forest.unity", 1, false)
        };
    }
}
