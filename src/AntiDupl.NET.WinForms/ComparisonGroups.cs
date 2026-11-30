using System;
using System.Collections.Generic;
using System.Linq;
using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    internal static class ComparisonGroups
    {
        public static IEnumerable<CoreImageInfo[]> FromPairs(IEnumerable<CoreResult> results)
        {
            var paths = StringComparer.OrdinalIgnoreCase;
            var images = new Dictionary<string, CoreImageInfo>(paths);
            var neighbours = new Dictionary<string, HashSet<string>>(paths);
            var pairs = results.Where(pair => pair.type == CoreDll.ResultType.DuplImagePair
                    && !string.IsNullOrEmpty(pair.first?.path) && !string.IsNullOrEmpty(pair.second?.path)
                    && !paths.Equals(pair.first.path, pair.second.path))
                .OrderBy(pair => pair.difference).ThenBy(pair => pair.first.path, paths)
                .ThenBy(pair => pair.second.path, paths).ToArray();

            foreach (CoreResult pair in pairs)
            {
                AddLink(pair.first, pair.second);
                AddLink(pair.second, pair.first);
            }

            // Cover every direct match. A match through an intermediate photo alone
            // cannot put two photos in the same group.
            foreach (CoreResult pair in pairs)
            {
                string first = pair.first.path, second = pair.second.path;
                if (!neighbours[first].Contains(second))
                    continue;

                var group = new List<string> { first, second };
                foreach (string candidate in neighbours[first].Order(paths))
                    if (neighbours[second].Contains(candidate) &&
                        group.All(member => neighbours[member].Contains(candidate)))
                        group.Add(candidate);

                for (int i = 0; i < group.Count; i++)
                for (int j = i + 1; j < group.Count; j++)
                {
                    neighbours[group[i]].Remove(group[j]);
                    neighbours[group[j]].Remove(group[i]);
                }
                yield return group.Select(path => images[path]).ToArray();
            }

            void AddLink(CoreImageInfo image, CoreImageInfo other)
            {
                if (images.TryAdd(image.path, image))
                    neighbours.Add(image.path, new HashSet<string>(paths));
                neighbours[image.path].Add(other.path);
            }
        }
    }
}
