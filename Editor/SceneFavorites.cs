namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;

    /// <summary>Local project preferences, keyed by GUID so scene moves preserve favorites.</summary>
    internal sealed class SceneFavorites
    {
        private readonly string _preferenceKey;
        private readonly HashSet<string> _guids = new(StringComparer.OrdinalIgnoreCase);
        internal event Action Changed;

        internal SceneFavorites(string preferenceKey)
        {
            _preferenceKey = preferenceKey;
            foreach (var token in EditorPrefs.GetString(preferenceKey, string.Empty).Split(';'))
            {
                if (TryNormalizeGuid(token, out var guid))
                    _guids.Add(guid);
            }
        }

        internal bool Contains(string guid) => guid != null && _guids.Contains(guid);

        internal void SetFavorite(string guid, bool favorite)
        {
            if (!TryNormalizeGuid(guid, out var normalized))
                return;

            var changed = favorite ? _guids.Add(normalized) : _guids.Remove(normalized);
            if (!changed)
                return;

            if (_guids.Count == 0)
            {
                EditorPrefs.DeleteKey(_preferenceKey);
                Changed?.Invoke();
                return;
            }

            var sortedGuids = new List<string>(_guids);
            sortedGuids.Sort(StringComparer.Ordinal);
            EditorPrefs.SetString(_preferenceKey, string.Join(";", sortedGuids));
            Changed?.Invoke();
        }

        private static bool TryNormalizeGuid(string value, out string normalized)
        {
            normalized = string.Empty;
            if (!Guid.TryParseExact(value, "N", out var guid) || guid == Guid.Empty)
                return false;

            normalized = guid.ToString("N");
            return true;
        }
    }
}
