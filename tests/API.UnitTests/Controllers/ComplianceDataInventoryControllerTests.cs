using System.Text.Json;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class ComplianceDataInventoryControllerTests
{
    [Theory]
    [InlineData("{}", null, null, false, null)]
    [InlineData("""{"isErasable":false,"description":null}""", false, null, true, null)]
    [InlineData("""{"isExportable":false,"description":"edit"}""", null, false, true, "edit")]
    [InlineData("""{"descriptionSpecified":true,"isExportable":true}""", null, true, false, null)]
    public async Task UpdatePreservesFieldPresence(
        string changes,
        bool? erase,
        bool? export,
        bool specified,
        string? description
    )
    {
        var id = Guid.NewGuid();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("opaque").Returns(id);
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<UpdateDataInventoryCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var controller = new ComplianceDataInventoryController(
            mediator,
            Substitute.For<ICurrentUser>(),
            encryption
        );
        var values = JsonSerializer.Deserialize<Dictionary<string, object?>>(changes)!;
        values["moduleName"] = "Identity";
        values["entityName"] = "User";
        values["fieldName"] = "Email";
        values["dataCategory"] = "PII";
        values["legalBasis"] = "Consent";
        var request = JsonSerializer.Deserialize<UpdateDataInventoryRequest>(
            JsonSerializer.Serialize(values),
            JsonSerializerOptions.Web
        )!;

        var response = await controller.UpdateDataInventoryItem("opaque", request, default);

        response.Should().BeOfType<NoContentResult>();
        await mediator
            .Received(1)
            .Send(
                Arg.Is<UpdateDataInventoryCommand>(command =>
                    command.Id == id
                    && command.IsErasable == erase
                    && command.IsExportable == export
                    && command.DescriptionOmitted == !specified
                    && command.Description == description
                    && command.Category == "PII"
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
