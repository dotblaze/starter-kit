using DotBlaze.Widgets;
using StarterKit.Models;

namespace StarterKit.Panel.Widgets;

public sealed class AccountStats : StatsOverviewWidget
{
    public override async Task<IReadOnlyList<Stat>> GetStats() =>
        [Stat.Make("Registered accounts", await User.Query().Count())];
}
