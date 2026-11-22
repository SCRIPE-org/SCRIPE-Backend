using System.Linq;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests verifying canonical CRM pipeline localization and Arabic protection against overwrite regressions.
/// </summary>
public class CrmPipelineLocalizationAndLocalesTests
{
    private readonly ICrmPipelineRepository _pipelineRepository =
        Substitute.For<ICrmPipelineRepository>();
    private readonly ICrmOpportunityRepository _opportunityRepository =
        Substitute.For<ICrmOpportunityRepository>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private readonly Guid _tenantId = Guid.NewGuid();

    public CrmPipelineLocalizationAndLocalesTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    raw != null
                    && raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw.Substring(4), "N", out var parsed)
                )
                {
                    return parsed;
                }

                return (Guid?)null;
            });
    }

    [Fact]
    public void CanonicalStageLocales_ShouldResolveAllCanonicalStages()
    {
        CanonicalStageLocales
            .TryGetStageLabelAr("default.discovery", out var disc)
            .Should()
            .BeTrue();
        disc.Should().Be("الاستكشاف");

        CanonicalStageLocales
            .TryGetStageLabelAr("default.closed_won", out var won)
            .Should()
            .BeTrue();
        won.Should().Be("إغلاق ناجح");

        CanonicalStageLocales
            .TryGetStageLabelAr("default.closed_lost", out var lost)
            .Should()
            .BeTrue();
        lost.Should().Be("إغلاق خاسر");

        CanonicalStageLocales.TryGetStageLabelAr("lead.new", out var lNew).Should().BeTrue();
        lNew.Should().Be("جديد");

        CanonicalStageLocales.TryGetStageLabelAr("lead.converted", out var lConv).Should().BeTrue();
        lConv.Should().Be("تم التحويل");
    }

    [Fact]
    public void CanonicalStageLocales_ShouldResolveAllCanonicalPipelines()
    {
        CanonicalStageLocales.TryGetPipelineNameAr("default", out var pName).Should().BeTrue();
        pName.Should().Be("مسار الصفقات القياسي");

        CanonicalStageLocales.TryGetPipelineNameAr("lead.default", out var lName).Should().BeTrue();
        lName.Should().Be("مسار تأهيل العملاء المحتملين القياسي");
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenLabelArOmitted_ShouldRetainOrFallbackToCanonicalArabic()
    {
        var existingPipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Commercial",
            NameAr = "مسار الصفقات القياسي",
            Version = 1,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    LabelAr = "الاستكشاف",
                },
            },
        };

        _pipelineRepository
            .GetDefaultPipelineWithTrackingAsync(Arg.Any<CancellationToken>())
            .Returns(existingPipeline);

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new UpdateDefaultPipelineCommand(
            "Commercial Updated",
            null, // NameAr omitted
            new List<UpdatePipelineStageItemDto>
            {
                new("default.discovery", 1, "Discovery Updated", null, 10, null), // LabelAr omitted
            },
            "auto"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingPipeline.NameAr.Should().Be("مسار الصفقات القياسي");
        existingPipeline.Stages.First().LabelAr.Should().Be("الاستكشاف");
    }

    [Fact]
    public async Task UpdatePipeline_WhenNewStageAddedWithoutLabelAr_ShouldFallbackToCanonicalArabic()
    {
        var existingPipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Key = "lead.default",
            NameEn = "Leads",
            NameAr = "مسار تأهيل العملاء المحتملين القياسي",
            Version = 1,
            Stages = new List<CrmPipelineStage>(),
        };

        _pipelineRepository
            .GetByIdWithStagesAsync(existingPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(existingPipeline);

        var handler = new UpdatePipelineCommandHandler(
            _pipelineRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new UpdatePipelineCommand(
            _idEncryption.Encrypt(existingPipeline.Id),
            "Leads",
            null,
            new List<UpdatePipelineStageItemDto> { new("lead.new", 1, "New", null, 10, null) },
            "auto",
            null,
            null,
            null,
            "lead"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingPipeline.Stages.First().LabelAr.Should().Be("جديد");
    }
}
