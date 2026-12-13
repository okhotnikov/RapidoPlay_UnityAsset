namespace RapidoPlay
{
    using System;
    using System.Collections.Generic;
    using UnityEditor;

    /// <summary>Most recently used scene GUIDs, newest first, scoped to one local project.</summary>
    internal sealed class SceneHistory
    {
        internal const int Capacity = 12;
        private readonly string _preferenceKey;
        private readonly List<string> _guids = new();

        internal IReadOnlyList<string> Guids => _guids;
        internal event Action Changed;

        internal SceneHistory(string preferenceKey)
        {
            _preferenceKey = preferenceKey;
            foreach (var token in EditorPrefs.GetString(preferenceKey, string.Empty).Split(';'))
            {
                if (!Guid.TryParseExact(token, "N", out var guid) || guid == Guid.Empty)
                    continue;

                var normalized = guid.ToString("N");
                if (!_guids.Contains(normalized))
                    _guids.Add(normalized);
                if (_guids.Count == Capacity)
                    break;
            }
        }

        internal void Record(string value)
        {
            if (!Guid.TryParseExact(value, "N", out var guid) || guid == Guid.Empty)
                return;

            var normalized = guid.ToString("N");
            if (_guids.Count > 0 && _guids[0] == normalized)
                return;

            _guids.Remove(normalized);
            _guids.Insert(0, normalized);
            if (_guids.Count > Capacity)
                _guids.RemoveAt(_guids.Count - 1);

            EditorPrefs.SetString(_preferenceKey, string.Join(";", _guids));
            Changed?.Invoke();
        }

        internal void Clear()
        {
            var hadEntries = _guids.Count != 0;
            _guids.Clear();
            EditorPrefs.DeleteKey(_preferenceKey);
            if (hadEntries)
                Changed?.Invoke();
        }
    }
}
