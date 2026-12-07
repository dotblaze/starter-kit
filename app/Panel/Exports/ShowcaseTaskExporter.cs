using DotBlaze.Actions.Exports;
using StarterKit.Panel.Resources.Showcase.Actions;

namespace StarterKit.Panel.Exports;

public sealed class ShowcaseTaskExporter : Exporter<ShowcaseTask>
{
    public override IReadOnlyList<ExportColumn> GetColumns() => [ExportColumn.Make("Title"), ExportColumn.Make("Status"), ExportColumn.Make("Notes")];
}
