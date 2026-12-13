namespace RapidoPlay
{
    using System.Collections.Generic;

    internal static class ScenePickerNavigation
    {
        internal static int RestoreIndex(IReadOnlyList<SceneEntry> scenes, string targetGuid)
        {
            if (!string.IsNullOrEmpty(targetGuid))
            {
                for (var i = 0; i < scenes.Count; i++)
                    if (!scenes[i].IsMissing && scenes[i].Guid == targetGuid)
                        return i;
            }
            return NextIndex(scenes, -1, 1);
        }

        internal static int NextIndex(IReadOnlyList<SceneEntry> scenes, int current, int direction)
        {
            if (scenes.Count == 0)
                return -1;

            var index = current < 0 || current >= scenes.Count ? (direction > 0 ? -1 : 0) : current;
            for (var step = 0; step < scenes.Count; step++)
            {
                index = (index + direction + scenes.Count) % scenes.Count;
                if (!scenes[index].IsMissing)
                    return index;
            }
            return -1;
        }
    }
}
