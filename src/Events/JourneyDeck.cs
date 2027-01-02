using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace GZR_KZB.Events;

// Do not add 32 entries to the global shuffle. Draw a small itinerary once
// per act, then let the base game's saved cursor / VisitedEventIds own it.
internal static class JourneyDeck
{
    internal static IEnumerable<EventModel> Pool(int act, bool longVisit)
    {
        if (act is < 0 or > 2) return [];
        if (longVisit) return RealmEvent.Catalog().Where(e => act switch
        {
            0 => e.Scene is 1 or 3 or 4 or 10 or 11 or 12,
            1 => e.Scene is >= 1 and <= 12,
            // Only one long visit per act. Leave a later destination for soil
            // earned during an Act 2 raid without biasing the draw by inventory.
            _ => e.Scene is 1 or 2 or >= 4 and <= 10 or >= 13 and <= 16
        });
        return TrailEvent.Catalog().Where(e => act switch
        {
            0 => e.Scene is >= 17 and <= 22 or 24 or 26 or 29,
            1 => e.Scene is not (19 or 32),
            _ => e.Scene is >= 21 and <= 32 and not 24
        });
    }

    internal static void Insert(RoomSet rooms, RunState run, int act)
    {
        var rng = new Rng(run.Rng.Seed, $"GZR_KZB.journey.{act}");
        var line = rooms.events;
        // In Act 2 all five early positions used to be conditional path events.
        // Keep one original encounter near the front even when all are eligible.
        int native = line.FindIndex(e => e is not PathEvent);
        if (native > 1)
        {
            var first = line[native];
            line.RemoveAt(native);
            line.Insert(rng.NextInt(2), first);
        }
        var shortPool = Pool(act, false).ToList();
        var realmPool = Pool(act, true).ToList();
        bool realm = rng.NextInt(100) < (act == 0 ? 58 : 84);
        bool deepFirst = realm && rng.NextInt(2) == 0;
        for (int i = 0; i < 2; i++)
        {
            var choices = (i == 0 ? deepFirst : realm && !deepFirst) ? realmPool : shortPool;
            var chosen = rng.NextInt(choices.Count);
            int slot = i == 0 ? rng.NextInt(3) : 3 + rng.NextInt(3);
            line.Insert(Math.Min(slot, line.Count), choices[chosen]);
            choices.RemoveAt(chosen);
        }
    }
}
