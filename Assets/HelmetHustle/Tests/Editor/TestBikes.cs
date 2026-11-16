using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;

namespace HelmetHustle.Tests
{
    internal static class TestBikes
    {
        // The smallest bike list the model accepts: 4 clusters of 24, mirrors 29/48/19, 35 outside raincoats.
        internal static IEnumerable<HeistBikeDefinition> Create()
        {
            var nextStation = 0;
            return Enumerable.Range(0, 96).Select(id =>
            {
                var mirrorCount = id < 29 ? 0 : id < 77 ? 1 : 2;
                var trunk = nextStation++;
                var mirrors = Enumerable.Range(0, mirrorCount).Select(_ => nextStation++).ToArray();
                var raincoat = id < 35 ? nextStation++ : -1;
                return new HeistBikeDefinition(id, id % 4, trunk, mirrors, raincoat);
            }).ToArray();
        }
    }
}
