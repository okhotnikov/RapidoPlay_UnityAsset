namespace RapidoPlay.Tests
{
    using System;
    using NUnit.Framework;
    using UnityEditor;

    public sealed class SceneMenuTests
    {
        private const string FirstGuid = "a123456789abcdef0123456789abcdef";
        private const string SecondGuid = "b123456789abcdef0123456789abcdef";
        private string _firstProjectKey;
        private string _secondProjectKey;

        [SetUp]
        public void SetUp()
        {
            var suffix = Guid.NewGuid().ToString("N");
            _firstProjectKey = "RapidoPlay.Tests.First." + suffix;
            _secondProjectKey = "RapidoPlay.Tests.Second." + suffix;
        }

        [TearDown]
        public void TearDown()
        {
            EditorPrefs.DeleteKey(_firstProjectKey);
            EditorPrefs.DeleteKey(_secondProjectKey);
        }

        [TestCase("Assets/Scenes/Main Menu.unity", "", true)]
        [TestCase("Assets/Scenes/Main Menu.unity", "   ", true)]
        [TestCase("Assets/Scenes/Main Menu.unity", "  MAIN menu  ", true)]
        [TestCase("Assets/Levels/Forest.unity", "levels/forest", true)]
        [TestCase("Assets/Levels/Forest.unity", "desert", false)]
        [TestCase("Assets/Сцены/Лес.unity", "лес", true)]
        public void SearchMatchesNameOrPathIgnoringCase(string path, string query, bool expected)
        {
            Assert.That(SceneCatalog.MatchesSearch(path, query), Is.EqualTo(expected));
        }

        [Test]
        public void FavoritesSurviveReopeningAndRemovingOnePreservesTheOther()
        {
            var favorites = new SceneFavorites(_firstProjectKey);
            favorites.SetFavorite(FirstGuid, true);
            favorites.SetFavorite(SecondGuid, true);

            var reopened = new SceneFavorites(_firstProjectKey);
            Assert.That(reopened.Contains(FirstGuid), Is.True);
            Assert.That(reopened.Contains(SecondGuid), Is.True);
            reopened.SetFavorite(FirstGuid, false);

            var reloaded = new SceneFavorites(_firstProjectKey);
            Assert.That(reloaded.Contains(FirstGuid), Is.False);
            Assert.That(reloaded.Contains(SecondGuid), Is.True);
        }

        [Test]
        public void FavoritesAreIsolatedByProjectKey()
        {
            new SceneFavorites(_firstProjectKey).SetFavorite(FirstGuid, true);

            Assert.That(new SceneFavorites(_secondProjectKey).Contains(FirstGuid), Is.False);
        }

        [Test]
        public void RemovingLastFavoriteDeletesThePreference()
        {
            var favorites = new SceneFavorites(_firstProjectKey);
            favorites.SetFavorite(FirstGuid, true);
            favorites.SetFavorite(FirstGuid, false);

            Assert.That(EditorPrefs.HasKey(_firstProjectKey), Is.False);
        }

        [Test]
        public void RepeatedAddsAndMixedCaseDoNotCreateDuplicates()
        {
            var favorites = new SceneFavorites(_firstProjectKey);
            favorites.SetFavorite(FirstGuid, true);
            favorites.SetFavorite(FirstGuid.ToUpperInvariant(), true);

            Assert.That(EditorPrefs.GetString(_firstProjectKey), Is.EqualTo(FirstGuid));
            favorites.SetFavorite(FirstGuid.ToUpperInvariant(), false);
            Assert.That(favorites.Contains(FirstGuid), Is.False);
        }

        [Test]
        public void MalformedPreferenceKeepsValidFavorites()
        {
            EditorPrefs.SetString(_firstProjectKey, "invalid;;" + FirstGuid + ";00000000000000000000000000000000");

            var favorites = new SceneFavorites(_firstProjectKey);
            Assert.That(favorites.Contains(FirstGuid), Is.True);
            Assert.That(favorites.Contains("invalid"), Is.False);
            Assert.That(favorites.Contains("00000000000000000000000000000000"), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Assets/Scenes/Main.unity")]
        [TestCase("00000000000000000000000000000000")]
        public void InvalidGuidIsNotPersisted(string guid)
        {
            var favorites = new SceneFavorites(_firstProjectKey);
            favorites.SetFavorite(guid, true);

            Assert.That(EditorPrefs.HasKey(_firstProjectKey), Is.False);
        }
    }

    public sealed class ScenePickerMotionTests
    {
        [Test]
        public void HoverFadesInAndOutThenStopsRequestingFrames()
        {
            var motion = new ScenePickerMotion();
            motion.BeginFrame(10, 0);
            Assert.That(motion.Hover(1, true), Is.Zero);
            Assert.That(motion.Animating, Is.True);
            motion.BeginFrame(10.08, 0);
            Assert.That(motion.Hover(1, true), Is.InRange(0.4f, 0.6f));
            motion.BeginFrame(10.2, 0);
            Assert.That(motion.Hover(1, true), Is.EqualTo(1));
            Assert.That(motion.Animating, Is.False);
            motion.Hover(1, false);
            motion.BeginFrame(10.28, 0);
            Assert.That(motion.Hover(1, false), Is.InRange(0.4f, 0.6f));
            motion.BeginFrame(10.4, 0);
            Assert.That(motion.Hover(1, false), Is.Zero);
            Assert.That(motion.Animating, Is.False);
        }

        [Test]
        public void ChangingTabsMidTransitionContinuesFromTheCurrentPosition()
        {
            var motion = new ScenePickerMotion();
            motion.BeginFrame(1, 2);
            motion.BeginFrame(1.08, 2);
            var intermediate = motion.TabPosition;
            Assert.That(intermediate, Is.InRange(0.9f, 1.1f));
            motion.BeginFrame(1.09, 0);
            Assert.That(motion.TabPosition, Is.EqualTo(intermediate));
            motion.BeginFrame(1.30, 0);
            Assert.That(motion.TabPosition, Is.Zero);
            Assert.That(motion.Animating, Is.False);
        }
    }
}
