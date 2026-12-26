using System;
using System.Collections.Generic;
using V3 = UnityEngine.Vector3;

/// <summary>
/// One gem's place: 'at' is its middle. It is a 4D thing, so the 3D view shows it near its q and the side view near its x and z.
/// Where the way itself is as wide as a whole island, a gem keeps to you a little, as the waddlers and the balloon do:
/// up to 'slide' of its place in x and z, and up to 'slideQ' of it along q ('drift': how far it moves in x, y, z for each step of q
/// then, for one over ground that rises or drifts).
/// </summary>
public class Gem
{
    public string name;
    public Vector4 at;
    public float slide, slideQ;
    public V3 drift = V3.zero;
}

/// <summary>
/// Where the gems are, level by level (the ones that waddlers wear are in Levels.Walker.gem). They stand where it is worth
/// going: over a gap or a wall, behind you, past the way, on top of something, in a fall.
///
/// How high: a gem is taken from 1.4 under it (your feet) to 0.4 over it. Over ground it hangs at 0.65. A single jump rises 1.4 and a double
/// jump 2.5, but only a perfect one does: hang none higher than 2.6 over ground for the first, 3.2 for the second (the owner took one at 3.5
/// for out of reach). One you grab in the air is yours once you stand on something
/// (Gems.cs), so there must be ground to come down on: Tools/gem-bot.mjs fetches every one with the real keys. Run it when you
/// move ground or gems.
/// </summary>
public static class GemPlaces
{
    const float Stand = 0.65f;

    static Gem G(string name, double x, double y, double z, double q, double slide = 0, double slideQ = 0)
    {
        return new Gem { name = name, at = new Vector4((float)x, (float)y, (float)z, (float)q), slide = (float)slide, slideQ = (float)slideQ };
    }

    static Gem Drifting(Gem g, double x, double y, double z) { g.drift = new V3((float)x, (float)y, (float)z); return g; }

    // on Ridge run and the side stretches of Switchback isles, played in the side view: it keeps to your x and z
    static Gem Side(string name, double q, double y, double z = 0) { return G(name, 0, y, z, q, 6); }

    // on The spire: a place by angle, distance from the middle, height and q (Spire.At)
    static Gem Round(string name, double a, double y, double q, double slide = 0, double slideQ = 0, double r = 6.2)
    {
        Vec4 p = Spire.At(a, r, y);
        return G(name, p.x, y, p.z, q, slide, slideQ);
    }

    static readonly Dictionary<string, Gem[]> places = new Dictionary<string, Gem[]>
    {
        { "Bounce meadow", new[]
        {
            G("Gem straight ahead", 0, 4 + Stand, 2.4, 0, 0, 2.6),
            G("Gem over the gap behind you along the 4th dimension", 0, 4.9 + Stand, 0, -5.6, 1.5),
            G("Gem over the first gap", 0, 6.1, 5.6, 0, 0, 2.6),
            G("Gem high over the low wall", 0, 7.7, 24, 0, 0.8, 1.6),
            G("Gem over the gap to the stepping stone", 0, 6.1, 28, 2.6, 2),
            G("Gem over the wall on the stepping stone", 0, 7.0, 33, 6.85, 1.6),
            Drifting(G("Gem on the sky island to the right", 10.5, 4.13 + Stand, 42.1, 8, 0, 2.4), 0, 5 / 38.0, 0),
            Drifting(G("Gem on the sky island to the left", -10.5, 3.08 + Stand, 45.9, 14, 0, 2.4), 0, -5 / 38.0, 0),
            G("Gem over the low wall on the green", 0, 7.0, 48.5, 11, 2),
            G("Gem at the far end of the little stone", 0, 4.9 + Stand, 54, 21.8, 1.5),
            G("Gem over the last gap", 0, 6.2, 57.9, 15.5, 0, 1.8),
        } },
        { "Ridge run", new[]
        {
            Side("Gem behind you, past the low wall", -3.4, Stand),
            Side("Gem over the low wall", 3, 2.9),
            Side("Gem over the first gap", 8.9, 2.2),
            Side("Gem over the drop", 25.3, 3.6),
            Side("Gem high over the tall wall", 31.5, 5.8),
            Side("Gem down in the gap", 43.5, -0.35),
            Side("Gem past the low wall", 51.6, 3.6),
            Side("Gem over the long gap", 68.6, 5.7),
            Side("Gem high over the taller wall", 73.5, 6.95), // the very spot the owner drew a box round
            Side("Gem over the last gap", 77.5, 4.2),
        } },
        { "Switchback isles", new[]
        {
            G("Gem on the stone beside the start", 0, 4.9 + Stand, 0, 4.4, 1.5),
            G("Gem on the stone beside Waddle isle", 0, 4 + Stand, 20, -5.4, 1.5),
            Side("Gem over the gap in the ridge", 8.8, 6.9, 30),
            Side("Gem down in the gap", 21.4, 3.9, 30),
            Side("Gem for a big bounce", 29, 7.8, 30),
            Side("Gem past the second ring", 42, 4.8 + Stand, 30),
            G("Gem on the stone beside Wide green", 0, 4 + Stand, 50, 41.2, 1.5),
            G("Gem on the raised end of Small isle", 0, 4.8 + Stand, 60, 31.6, 1.5),
            G("Gem over the gap to Small isle", 0, 6.2, 55.1, 37, 0, 1.6),
            Side("Gem in the big drop", 70.5, 5.9, 70),
            Side("Gem past the fourth ring", 90.6, 4.8 + Stand, 70),
            G("Gem on the stone beside Last green", 0, 4 + Stand, 90, 90.4, 1.5),
        } },
        { "The shuttle", new[]
        {
            G("Gem the other way along the 4th dimension", 0, 4 + Stand, 0, 9.2, 1.5),
            G("Gem over the gap on the starting island", 0, 6.1, 0, -2.4, 1.5),
            G("Gem over the shuttle's first wall", 0, 6.7, 9.95, -7.05, 1.2),
            G("Gem over the shuttle's gap", 0, 6.2, 17, 0, 1.2),
            G("Gem high over the shuttle", 0, 7.5, 20.75, 3.75, 1.2),
            G("Gem at the shuttle's edge", -2.5, 4 + Stand, 25.4, 8.4),
            G("Gem over the wall on the far island", 0, 7, 34, 8.15, 1.5),
            G("Gem over the gap before the balloon", 0, 6.1, 34, 2.4, 1.5),
        } },
        { "Drifting islands", new[]
        {
            G("Gem behind you along the 4th dimension", 1.8, 4 + Stand, 0, -4.2, 1.2),
            G("Gem over the low wall", 8.55, 6.8, 0, 2.55, 1.2),
            G("Gem between the two islands", 15.6, 6.2, 0, 5, 0, 0.6),
            G("Gem at the edge of the second island", 20.7, 4 + Stand, 2.6, 4.1),
            G("Gem over the gap in the second island", 22.47, 6.2, 0, -1.4, 1.2),
            G("Gem high over the wall where the ride ends", 23.9, 7.1, 0, -5.65, 1.2),
            G("Gem at the far end of the far shore", 30, 4 + Stand, 0, 3, 1.2),
        } },
        { "Ghost doors", new[]
        {
            G("Gem behind the low wall at the start", 0, 4 + Stand, 2, -4.6, 1.5),
            G("Gem in the first door", 0, 6.2, 8, 3.2, 1.5, 0.6),
            G("Gem over the hole behind the first door", 0, 6.1, 12, 0, 1.5),
            G("Gem in the wrong corner", 0, 4 + Stand, 20, 4.4, 1.5),
            G("Gem over the second hole", 0, 6.1, 28, 2.5, 1.5),
            G("Gem behind the wall before the last door", 0, 4 + Stand, 28, -4.6, 1.5),
            G("Gem in the corner far from the balloon", 0, 4 + Stand, 35, -4.3, 1.5),
        } },
        { "Rising pillars", new[]
        {
            G("Gem over the gap at the start", 0, 4 + Stand, 0, 3.9, 1.5),
            G("Gem over the gap in the rising pillar", 0, 9.9, 8, -0.1, 0.8),
            G("Gem at the very top of the rising pillar", 0, 11.6 + Stand, 8, 7.2, 0.8),
            Drifting(G("Gem between the pillars", 0, 11.2, 11.3, 4, 0, 1.5), 0, 0.3, 0),
            G("Gem over the gap in the sinking pillar", 0, 11.9, 15, 0.1, 0.8),
            G("Gem at the foot of the sinking pillar", 0, 6.3 + Stand, 15, 7.4, 0.8),
            G("Gem far along the high ledge", 0, 14 + Stand, 22, 3.8, 1.5),
        } },
        { "Squeeze chimney", new[]
        {
            G("Gem in the corner behind you", 3.4, 4 + Stand, -7.5, -5, 0, 0.8),
            G("Gem over the gap on the way in", 0, 6.1, -4, -3, 2.5),
            G("Gem between the walls", 0, 7.4, 0.2, 5.2, 0, 0.7),
            G("Gem higher between the walls", 0, 9.8, 0.2, 5.2, 0, 0.7),
            G("Gem over the top of the walls", 0, 14.1, 0.4, 5.2, 0, 0.7),
            G("Gem on the far half of the top ledge", 0, 11 + Stand, 6.5, -2.4, 1.5),
        } },
        { "Blind leap", new[]
        {
            G("Gem behind the wall on the cliff", 0, 4 + Stand, 0, -5, 1.5),
            G("Gem in the first fall", 0, 1.2, 3, 1.8, 1.5),
            G("Gem on the ledge beside the hidden one", 0, -0.1 + Stand, 8, 8, 1.5),
            G("Gem in the second fall", 0, -3.2, 10, 1.9, 1.2),
            G("Gem on the ledge beside the deeper one", 0, -5.1 + Stand, 16.5, -4.5, 1.5),
            G("Gem in the last fall", 0, -8, 23.2, 0, 0.8, 1.6),
            G("Gem on the valley's far side", 0, -10.1 + Stand, 24, 5.2, 1.5),
        } },
        { "The spire", new[]
        {
            Round("Gem beside the start", 0, 4.8 + Stand, 4, 1.5, 0, 7.4),
            Round("Gem between two steps", 92, 8.4, 0, 0, 1.2),
            Round("Gem on the stone beside the way", 155, 10.1 + Stand, 0.9, 0.8),
            Round("Gem on the far stone beside the way", 195, 11.2 + Stand, 9.1, 0.8),
            Round("Gem over the end of the side climb", 238, 16.2, 14.3, 1.2),
            Round("Gem in the shaft", 238, 20.2, 5.55, 1.2),
            Round("Gem on the stone past the lantern", 238, 23.7 + Stand, -0.9, 0.9),
            Carried("Gem over the carrying stone's wall", 9.45, 2.3),
            Round("Gem past the end of the ride", 387, 31 + Stand, 20.9, 0.8),
            Round("Gem in the cleft", 117.2, 34.1, 17.6, 0, 1.4, 5.7),
            Round("Gem high over the bounce cap", 176, 42.6, 17.6, 0.6, 0.6),
            Round("Gem on the stone past the caps", 212, 46.4 + Stand, 28.8, 0.8),
            Round("Gem where the caps throw you", 338, 52.4 + Stand, 26.2, 0.9),
            Round("Gem on a loose stone beside the way", 400, 53.8 + Stand, 29.9, 0.7),
            Round("Gem on the last loose stone beside the way", 502, 58.1 + Stand, 18.3, 0.7),
            Round("Gem at the end of the summit", 536, 64 + Stand, 19.6, 1, 0, 3.6),
        } },
        { "The 4D garden", new[]
        {
            G("Gem on the mushroom", -2.5, 4.95 + Stand, -8, 0),
            G("Gem in the corner behind the crystals", 7.4, 4 + Stand, -7, 0, 0, 1),
            G("Gem high in the gateway", 0, 6.9, 0, -0.4),
            G("Gem on the picnic table", -5.5, 5.1 + Stand, 4, 0, 0, 0.4),
            G("Gem on the boulder", 5, 5.45 + Stand, 3, 0),
            G("Gem on the boulder far along the 4th dimension", -3, 5.5 + Stand, -2, -7),
            G("Gem up on the terrace", 0, 4.8 + Stand, 0, 10.5, 1.5),
            G("Gem behind the giant crystal", -4.6, 4 + Stand, 13.6, 7, 0, 0.8),
            G("Gem under the giant", 0, 4 + Stand, 9.5, 0, 0, 0.8),
            G("Gem beside someone far along the 4th dimension", 1.2, 4 + Stand, 12.5, -7, 0, 0.8),
        } },
    };

    // over the carrying stone at q
    static Gem Carried(string name, double q, double over)
    {
        Vec4 p = Spire.Carry(q);
        return G(name, p.x, p.y + over, p.z, q, 0.8);
    }

    public static Gem[] Of(Levels.Level level)
    {
        Gem[] g;
        return places.TryGetValue(level.name, out g) ? g : new Gem[0];
    }

    /// <summary>All the gems of a level: those in their places and those that waddlers wear.</summary>
    public static int Total(Levels.Level level)
    {
        int n = Of(level).Length;
        if (level.walkers != null) foreach (Levels.Walker w in level.walkers) if (w.gem) n++;
        return n;
    }
}
