using DotBlaze.Actions.Imports;
using StarterKit.Models;

namespace StarterKit.Panel.Imports;

public sealed class PostImporter : Importer<Post>
{
    public override IReadOnlyList<ImportColumn> GetColumns() => [ImportColumn.Make("Title").RequiredMapping(), ImportColumn.Make("Body").RequiredMapping()];
    public override Task<Post?> ResolveRecord(Query<Post> query, IReadOnlyDictionary<string, string> data) => query.Where(p => p.Title == data["Title"]).First();
}
