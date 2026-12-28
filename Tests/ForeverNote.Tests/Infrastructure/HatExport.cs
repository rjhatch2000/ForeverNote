using System.Text;
using System.Text.Json;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// A file like the one of scripts/Export-TasksInAHat.sql
/// </summary>
public class HatExport
{
    public List<string> Lines { get; } = [];

    public Guid Add(string table, object row)
    {
        var id = Guid.NewGuid();
        var values = JsonSerializer.SerializeToNode(row)!.AsObject();
        if (!values.ContainsKey("Id"))
            values["Id"] = id;
        Lines.Add($"{{\"table\":\"{table}\",\"row\":{values.ToJsonString()}}}");
        return id;
    }

    public string Text => string.Join("\r\n", Lines.Append($"{{\"table\":\"End\",\"row\":{{\"Count\":{Lines.Count}}}}}"));

    public byte[] Content => Encoding.UTF8.GetBytes(Text);
}
