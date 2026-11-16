using System.Collections.Generic;
using System.Linq;

namespace HelmetHustle.Domain
{
    // One host-owned tracker per player. Duplicate scene IDs describe one logical area.
    public sealed class SlipperyAreaEntries
    {
        readonly HashSet<int> inside = new HashSet<int>();
        int round = -1;

        public int[] Update(int roundNumber, IEnumerable<int> areaIds)
        {
            if (round != roundNumber) { inside.Clear(); round = roundNumber; }
            var current = new HashSet<int>(areaIds);
            var entered = current.Where(id => !inside.Contains(id)).OrderBy(id => id).ToArray();
            inside.Clear();
            inside.UnionWith(current);
            return entered;
        }
    }

    public sealed class ContinuousObservation
    {
        double since = -1;

        public bool Advance(bool observed, double now, double duration)
        {
            if (!observed) { since = -1; return false; }
            if (since < 0) since = now;
            return now - since >= duration;
        }
    }
}
