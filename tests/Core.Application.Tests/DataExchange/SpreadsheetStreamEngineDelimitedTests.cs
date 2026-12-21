using System.Text;
using AstraFlow.Assertions;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;

namespace Core.Application.Tests.DataExchange;

public sealed class SpreadsheetStreamEngineDelimitedTests
{
    [Theory]
    [InlineData("customers.csv", ",")]
    [InlineData("customers.tsv", "\t")]
    public async Task PreviewAndImport_PreserveColumnPositionsAndMissingFields(
        string fileName,
        string separator
    )
    {
        var text =
            $"Name{separator}{separator}Email\r\nنور{separator}ignored{separator}first@example.test\r\nSam{separator}ignored\r\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var engine = new SpreadsheetStreamEngine();
        var sheet = (await engine.ValidateAndInspectAsync(stream, fileName)).Sheets.Single();
        sheet.Headers.Count.Should().Be(2);
        sheet.SampleRows[0]["Email"].Should().Be("first@example.test");
        sheet.SampleRows[1]["Email"].Should().BeNull();

        stream.Position = 0;
        var rows = new List<SpreadsheetRow>();
        await foreach (var row in engine.ReadRowsAsync(stream, fileName, null))
            rows.Add(row);
        rows.Count.Should().Be(2);
        rows[0].Cells["Name"].Should().Be("نور");
        rows[0].Cells["Email"].Should().Be("first@example.test");
        rows[1].Cells["Email"].Should().BeNull();
        stream.CanRead.Should().BeTrue();
    }

    [Theory]
    [InlineData("customers.csv", ",")]
    [InlineData("customers.tsv", "\t")]
    public async Task ExportAndRead_RetainQuotedTextAndNeutralizeFormula(
        string fileName,
        string separator
    )
    {
        string[] headers = ["Name", "Note"];
        var name = $"نور{separator}\"Sam\"\nSecond line";
        var row = new Dictionary<string, string?> { ["Name"] = name, ["Note"] = "=1+1" };
        var bytes = await ScripeCsvWriter.WriteBytesAsync(
            separator,
            headers,
            headers,
            [row, row],
            maxRows: 1
        );
        Encoding
            .UTF8.GetString(bytes)
            .Should()
            .Be(
                $"\uFEFF\"Name\"{separator}\"Note\"\r\n\"نور{separator}\"\"Sam\"\"\nSecond line\"{separator}\"'=1+1\"\r\n"
            );
        using var stream = new MemoryStream(bytes);
        var engine = new SpreadsheetStreamEngine();
        var rows = new List<SpreadsheetRow>();
        await foreach (var item in engine.ReadRowsAsync(stream, fileName, null))
            rows.Add(item);
        rows.Should().ContainSingle();
        rows[0].Cells["Name"].Should().Be(name);
        rows[0].Cells["Note"].Should().Be("'=1+1");
    }
}
