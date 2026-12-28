using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Traveta me një hapje të vogël: brinjët vazhdojnë pas saj.</summary>
public class JoistHoleTests
{
    [Fact]
    public void Ribs_continue_behind_a_hole_in_the_joists()
    {
        SlabCase J() => Room(12000, 4500).SlabOf("ST 30 traveta një drejtim", 300, 0, -150, -150, 12150, -150, 12150, 4650, -150, 4650);
        int full = J().Joists().Panels.Sum(p => p.Dirs[0].Ribs), hole = J().Hole(2000, 1750, 3000, 1750, 3000, 2750, 2000, 2750).Joists().Panels.Sum(p => p.Dirs[0].Ribs);
        // hapja 1 × 1 m pret 2 brinjë; pjesa 0–2 m përtej saj i mban ende brinjët e veta
        Assert.True(hole >= full, $"{hole} nga {full}");
    }
}
