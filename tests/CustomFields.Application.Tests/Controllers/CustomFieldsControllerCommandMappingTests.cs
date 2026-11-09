using System.Reflection;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Common;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.Controllers;

#pragma warning disable CS8600, CS8602, CS8604

/// <summary>
/// Pins that the controller actually FORWARDS every request property into the command.
///
/// WHY THIS IS A SEPARATE FILE FROM THE TYPE-SHAPE PINS
/// ---------------------------------------------------
/// <c>CustomFieldPropertyForwardingTests</c> compares the request and command TYPES. That is a useful
/// check, and it is not the one that catches the bug this file exists for: when <c>OptionsAr</c> was
/// silently dropped, the request had it, the command had it, the handler mapped it, and the response
/// exposed it. Only the controller's <c>new CreateCustomFieldCommand(...)</c> argument list was one
/// short. A type-shape comparison passes that every time.
///
/// So these tests send a request with a DISTINCT value in every property and compare the captured
/// command property-by-property, by reflection. A property added to the request but not forwarded
/// fails here, without anyone having to remember to extend an assertion list.
///
/// The failure mode being defended against is silence: the feature appeared to work end to end, the
/// build was green, and every Arabic option label a user typed was discarded server-side.
/// </summary>
public sealed class CustomFieldsControllerCommandMappingTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly CustomFieldsController _controller;

    public CustomFieldsControllerCommandMappingTests()
    {
        _controller = new CustomFieldsController(_mediator);
        _mediator
            .Send(Arg.Any<CreateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success("enc-new-id"));
        _mediator
            .Send(Arg.Any<UpdateCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    /// <summary>
    /// Every property carries a value distinguishable from its type's default, so a forwarded-but-
    /// hardcoded argument fails just as loudly as a dropped one.
    /// </summary>
    private static CreateCustomFieldRequest FullyPopulatedCreate() =>
        new(
            EntityTypeKey: "staff",
            Key: "jersey_size",
            LabelEn: "Jersey size",
            LabelAr: "مقاس القميص",
            PlaceholderEn: "Pick a size",
            PlaceholderAr: "اختر مقاسا",
            ValueType: CustomFieldValueType.Select,
            IsRequired: true,
            Options: "Small\nLarge",
            SortOrder: 7,
            IsGlobal: true,
            ValidatorKind: ValidatorKind.PostalCode,
            ValidatorParam: "EG",
            FieldGroupId: "enc-group-id",
            OptionsAr: "صغير\nكبير",
            Sensitivity: FieldSensitivity.Confidential,
            IsExportable: false,
            // Distinguishable from the property's default (null), same rule every value here follows --
            // otherwise a controller that hardcoded null would forward "correctly" and this sweep would say
            // nothing. Deliberately inconsistent with ValueType above (a Select field cannot be pinned):
            // this test asserts FORWARDING only, and the handler's own gate is what refuses the
            // combination. Its refusal is pinned by CustomFieldReferenceTargetOwnershipDriftTests.
            ReferenceTargetEntityTypeKey: "hrms.staff-member"
        );

    private static UpdateCustomFieldRequest FullyPopulatedUpdate() =>
        new(
            LabelEn: "Jersey size",
            LabelAr: "مقاس القميص",
            PlaceholderEn: "Pick a size",
            PlaceholderAr: "اختر مقاسا",
            IsRequired: true,
            Options: "Small\nLarge",
            SortOrder: 7,
            IsActive: false,
            ValidatorKind: ValidatorKind.PostalCode,
            ValidatorParam: "EG",
            FieldGroupId: "enc-group-id",
            OptionsAr: "صغير\nكبير",
            Sensitivity: FieldSensitivity.Confidential,
            IsExportable: false,
            ReferenceTargetEntityTypeKey: "hrms.staff-member"
        );

    private static IEnumerable<PropertyInfo> PublicProps(Type t) =>
        t.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>
    /// Compares every same-named property on request and command, returning the mismatches.
    /// </summary>
    private static List<string> Mismatches(object request, object command, ISet<string> skip)
    {
        var commandProps = PublicProps(command.GetType()).ToDictionary(p => p.Name);
        var mismatches = new List<string>();

        foreach (var requestProp in PublicProps(request.GetType()))
        {
            if (
                skip.Contains(requestProp.Name)
                || !commandProps.TryGetValue(requestProp.Name, out var commandProp)
            )
            {
                continue;
            }

            var sent = requestProp.GetValue(request);
            var received = commandProp.GetValue(command);
            if (!Equals(sent, received))
            {
                mismatches.Add(
                    $"{requestProp.Name}: sent {sent ?? "null"}, command got {received ?? "null"}"
                );
            }
        }

        return mismatches;
    }

    [Fact]
    public async Task CreateCustomField_ShouldForwardEveryRequestProperty()
    {
        var request = FullyPopulatedCreate();

        await _controller.CreateCustomField(request, CancellationToken.None);

        var command = (CreateCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is CreateCustomFieldCommand);

        Mismatches(request, command, new HashSet<string>())
            .Should()
            .BeEmpty("the controller must forward every property the client sent");
    }

    [Fact]
    public async Task UpdateCustomField_ShouldForwardEveryRequestProperty()
    {
        var request = FullyPopulatedUpdate();

        await _controller.UpdateCustomField("enc-id", request, CancellationToken.None);

        var command = (UpdateCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is UpdateCustomFieldCommand);

        // IsActive is skipped: the request's bool? is deliberately coerced by the controller
        // (`request.IsActive ?? true`), so an equality check on the raw values is wrong here. Its
        // coercion is asserted separately below.
        Mismatches(request, command, new HashSet<string> { "IsActive" })
            .Should()
            .BeEmpty("the controller must forward every property the client sent");
    }

    [Fact]
    public async Task UpdateCustomField_ShouldForwardIsActiveFalse_NotCoerceItToTrue()
    {
        // The null-coalesce is for an OMITTED flag. An explicit false must survive, or deactivating a
        // field through the API would silently do nothing -- and the caller would get a 204.
        await _controller.UpdateCustomField(
            "enc-id",
            FullyPopulatedUpdate() with
            {
                IsActive = false,
            },
            CancellationToken.None
        );

        var command = (UpdateCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is UpdateCustomFieldCommand);

        command.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateCustomField_ShouldTreatAnOmittedIsActiveAsTrue()
    {
        await _controller.UpdateCustomField(
            "enc-id",
            FullyPopulatedUpdate() with
            {
                IsActive = null,
            },
            CancellationToken.None
        );

        var command = (UpdateCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is UpdateCustomFieldCommand);

        command.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateCustomField_ShouldForwardTheRouteIdAsTheCommandId()
    {
        // The one command property with no request counterpart, so the reflection sweep skips it.
        await _controller.UpdateCustomField(
            "enc-route-id",
            FullyPopulatedUpdate(),
            CancellationToken.None
        );

        var command = (UpdateCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is UpdateCustomFieldCommand);

        command.Id.Should().Be("enc-route-id");
    }

    [Fact]
    public async Task DeleteCustomField_ShouldForwardTheForceFlag()
    {
        _mediator
            .Send(Arg.Any<DeleteCustomFieldCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        await _controller.DeleteCustomField("enc-id", force: true, CancellationToken.None);

        var command = (DeleteCustomFieldCommand)
            _mediator
                .ReceivedCalls()
                .Select(c => c.GetArguments()[0])
                .Single(a => a is DeleteCustomFieldCommand);

        // A dropped force flag would turn every confirmed delete into a 409 the user already
        // answered -- the gate would be unbypassable and the field undeletable.
        command.Force.Should().BeTrue();
    }
}
