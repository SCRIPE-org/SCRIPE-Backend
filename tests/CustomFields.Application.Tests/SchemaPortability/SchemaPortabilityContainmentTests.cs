using System.Text.Json;
using AwesomeAssertions;
using CustomFields.Application.SchemaPortability;

namespace CustomFields.Application.Tests.SchemaPortability;

public sealed class SchemaPortabilityContainmentTests
{
    [Fact]
    public void Containment_ShouldBeFailClosedAndExposeOneStableCode()
    {
        SchemaPortabilityContainment.IsTemporarilyDisabled.Should().BeTrue();
        SchemaPortabilityContainment
            .ErrorCode.Should()
            .Be("CUSTOM_FIELDS_SCHEMA_PORTABILITY_TEMPORARILY_DISABLED");
    }

    [Fact]
    public void ContainmentMessage_ShouldExistInEnglishAndArabic()
    {
        var english = ReadMessage("en.json");
        var arabic = ReadMessage("ar.json");

        english
            .Should()
            .Be(
                "Schema portability is temporarily unavailable while its scope contract is upgraded."
            );
        arabic.Should().NotBeNullOrWhiteSpace();
        arabic.Should().NotBe(english);
        arabic.Should().NotContain("{");
        arabic.Should().NotContain("}");
    }

    private static string? ReadMessage(string fileName)
    {
        var path = Path.Combine(
            FindBackendRoot(),
            "src",
            "Modules",
            "CustomFields",
            "CustomFields.Application",
            "Resources",
            fileName
        );

        File.Exists(path).Should().BeTrue($"expected {path} to exist");
        using var document = JsonDocument.Parse(File.ReadAllText(path));

        return document
            .RootElement.GetProperty("customFields")
            .GetProperty("schemaPortability")
            .GetProperty("temporarilyDisabled")
            .GetString();
    }

    private static string FindBackendRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            directory is not null
            && !File.Exists(Path.Combine(directory.FullName, "SCRIPE-Backend.slnx"))
        )
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException(
                $"Could not locate SCRIPE-Backend.slnx from {AppContext.BaseDirectory}."
            );
    }
}
