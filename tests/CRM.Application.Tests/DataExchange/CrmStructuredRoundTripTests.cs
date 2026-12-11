using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Services;
using CRM.Application;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using CustomFields.Infrastructure.Services;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CRM.Application.Tests.DataExchange;

/// <summary>
/// End-to-end round-trip verification for CRM structured export and re-import
/// (<c>crm.lead</c> and <c>crm.opportunity</c>) across English LTR and Arabic RTL workbooks,
/// international E.164 phones, decimal amounts, ISO dates, <c>cf:*</c> custom fields
/// (with <c>Id</c> selected and omitted), <c>_scripe_meta</c> column-key auto-resolution,
/// optional <c>Summary</c> sheet generation, and CSV formula neutralization (CWE-1236).
/// </summary>
public sealed partial class CrmStructuredRoundTripTests
{
    private const string EvidenceRootDirectory =
        @"C:\Users\seifmoustafa\.gemini\antigravity\brain\ab1821f0-ed06-482b-9f93-76faec10ddc8\phase2-evidence";

    [GeneratedRegex(
        @"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex RawGuidRegex();

    [Fact]
    public async Task CrmLead_ExportEditReimport_EnWithIdAndArWithoutId_RoundTripsPhonesDecimalsDatesAndCustomFields()
    {
        var tenantId = Guid.NewGuid();
        var h = BuildHarness(tenantId);

        await SeedLeadCustomFieldsAsync(h.CfDb, tenantId);

        var lead1Id = Guid.NewGuid();
        var lead2Id = Guid.NewGuid();
        var lead1 = new CrmLead
        {
            Id = lead1Id,
            TenantId = tenantId,
            OwnerUserId = h.ActorUserId,
            Title = "Al-Ahly Academy Expansion / توسعة أكاديمية الأهلي",
            FirstName = "Omar",
            LastName = "El-Sayed",
            CompanyName = "Al-Ahly Sports Co.",
            Email = "omar.elsayed@alahly.eg",
            Phone = "+201001234567",
            Source = "Website",
            EstimatedValue = 75250.50m,
            Currency = "EGP",
            Status = LeadStatus.New,
            Notes = "Multi-pitch floodlight upgrade / ترقية إضاءة الملاعب",
            CreatedBy = h.ActorUserId,
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        var lead2 = new CrmLead
        {
            Id = lead2Id,
            TenantId = tenantId,
            OwnerUserId = h.ActorUserId,
            Title = "Al-Hilal Club Sponsorship / رعاية نادي الهلال",
            FirstName = "Tariq",
            LastName = "Al-Harbi",
            CompanyName = "Crescent Sports Co.",
            Email = "tariq.harbi@hilal.sa",
            Phone = "+966501234567",
            Source = "Referral",
            EstimatedValue = 150000.75m,
            Currency = "SAR",
            Status = LeadStatus.Working,
            Notes = "VIP hospitality box inquiry / جناح كبار الشخصيات",
            CreatedBy = h.ActorUserId,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        h.CrmDb.Leads.AddRange(lead1, lead2);
        await h.CrmDb.SaveChangesAsync();

        await SeedCustomFieldValuesAsync(
            h.CfDb,
            tenantId,
            "crm.lead",
            lead1Id,
            new Dictionary<string, object?>
            {
                ["club_tier"] = "Gold-EG",
                ["alt_phone"] = "+201009876543",
                ["target_date"] = new DateOnly(2026, 12, 15),
                ["budget_cap"] = 125000.50m,
            }
        );
        await SeedCustomFieldValuesAsync(
            h.CfDb,
            tenantId,
            "crm.lead",
            lead2Id,
            new Dictionary<string, object?>
            {
                ["club_tier"] = "Platinum-SA",
                ["alt_phone"] = "+966551112233",
                ["target_date"] = new DateOnly(2027, 1, 20),
                ["budget_cap"] = 280000.00m,
            }
        );

        // 1A. Export EN with Id SELECTED + cf:* custom fields
        IReadOnlyList<string> enSelected =
        [
            "Id",
            "Title",
            "FirstName",
            "LastName",
            "CompanyName",
            "Email",
            "Phone",
            "EstimatedValue",
            "Currency",
            "Status",
            "Notes",
            "cf:club_tier",
            "cf:alt_phone",
            "cf:target_date",
            "cf:budget_cap",
        ];

        var enExport = await h.Orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "crm.lead",
                Format: "xlsx",
                Locale: "en",
                SelectedColumns: enSelected
            )
        );
        enExport.IsSuccess.Should().BeTrue(enExport.Error?.Message);

        VerifyStyledXlsxWorkbook(
            enExport.Value.Bytes,
            expectedSheetName: "Commercial Leads",
            isArabic: false,
            expectedHeaders:
            [
                "System ID",
                "Lead Title",
                "First Name",
                "Last Name",
                "Company / Organization",
                "Email Address",
                "Phone Number",
                "Estimated Value",
                "Currency",
                "Lead Status",
                "Notes",
                "Club Tier",
                "Alternate Phone",
                "Target Onboarding Date",
                "Budget Cap",
            ],
            expectedColumnKeyMap: new Dictionary<string, string>
            {
                ["System ID"] = "Id",
                ["Lead Title"] = "Title",
                ["Phone Number"] = "Phone",
                ["Estimated Value"] = "EstimatedValue",
                ["Club Tier"] = "cf:club_tier",
                ["Alternate Phone"] = "cf:alt_phone",
                ["Target Onboarding Date"] = "cf:target_date",
                ["Budget Cap"] = "cf:budget_cap",
            },
            expectedPhones: ["+201001234567", "+966501234567", "+201009876543", "+966551112233"],
            forbiddenRawGuids: [tenantId, lead1Id, lead2Id, h.ActorUserId]
        );

        // Verify encrypted System ID decrypts cleanly via IIdEncryptionService (never raw Guid)
        using (var enCheckWb = new XLWorkbook(new MemoryStream(enExport.Value.Bytes)))
        {
            var ws = enCheckWb.Worksheet("Commercial Leads");
            var encryptedIds = new[] { ws.Cell(2, 1).GetString(), ws.Cell(3, 1).GetString() };
            encryptedIds
                .Should()
                .OnlyContain(v => !string.IsNullOrWhiteSpace(v) && !Guid.TryParse(v, out _));
            var decryptedIds = encryptedIds
                .Select(v => h.IdEncryption.TryDecrypt(v)!.Value)
                .ToList();
            decryptedIds.Should().Contain(lead1Id);
            decryptedIds.Should().Contain(lead2Id);
            ws.Cell(2, 12).GetString().Should().BeOneOf("Gold-EG", "Platinum-SA");
        }

        PersistEvidenceFile("crm-leads-en-roundtrip.xlsx", enExport.Value.Bytes);

        // Simulate Excel user editing EN workbook under localized English headers + adding a new lead
        byte[] mutatedEnBytes;
        using (var editMs = new MemoryStream(enExport.Value.Bytes))
        using (var wb = new XLWorkbook(editMs))
        {
            var ws = wb.Worksheet("Commercial Leads");
            var colMap = BuildHeaderColIndexMap(ws);

            var rowForLead1 = FindRowByCellValue(
                ws,
                colMap["Email Address"],
                "omar.elsayed@alahly.eg"
            );
            ws.Cell(rowForLead1, colMap["Phone Number"]).Value = "+201007654321";
            ws.Cell(rowForLead1, colMap["Estimated Value"]).Value = 88500.25m;
            ws.Cell(rowForLead1, colMap["Club Tier"]).Value = "Platinum-Updated";
            ws.Cell(rowForLead1, colMap["Alternate Phone"]).Value = "+966559876543";
            ws.Cell(rowForLead1, colMap["Target Onboarding Date"]).Value = new DateTime(
                2027,
                3,
                15
            );
            ws.Cell(rowForLead1, colMap["Budget Cap"]).Value = 195000.75m;

            var newRowIdx = (ws.LastRowUsed()?.RowNumber() ?? 1) + 1;
            ws.Cell(newRowIdx, colMap["Lead Title"]).Value =
                "Zayed Sports City / مدينة زايد الرياضية";
            ws.Cell(newRowIdx, colMap["First Name"]).Value = "Khalid";
            ws.Cell(newRowIdx, colMap["Last Name"]).Value = "Al-Mansoor";
            ws.Cell(newRowIdx, colMap["Company / Organization"]).Value = "Zayed Sports Holdings";
            ws.Cell(newRowIdx, colMap["Email Address"]).Value = "khalid@zayedsports.ae";
            ws.Cell(newRowIdx, colMap["Phone Number"]).Value = "+971501234567";
            ws.Cell(newRowIdx, colMap["Estimated Value"]).Value = 210000.50m;
            ws.Cell(newRowIdx, colMap["Currency"]).Value = "AED";
            ws.Cell(newRowIdx, colMap["Lead Status"]).Value = "New";
            ws.Cell(newRowIdx, colMap["Notes"]).Value = "Added in Excel under EN headers";
            ws.Cell(newRowIdx, colMap["Club Tier"]).Value = "Enterprise-UAE";
            ws.Cell(newRowIdx, colMap["Alternate Phone"]).Value = "+201009998877";
            ws.Cell(newRowIdx, colMap["Target Onboarding Date"]).Value = new DateTime(2027, 6, 1);
            ws.Cell(newRowIdx, colMap["Budget Cap"]).Value = 300000.00m;

            using var outMs = new MemoryStream();
            wb.SaveAs(outMs);
            mutatedEnBytes = outMs.ToArray();
        }

        // Feed mutated EN .xlsx directly back into Inspect -> DryRun -> ExecuteImport
        var enReimport = await InspectDryRunAndImportAsync(
            h.Orchestrator,
            "crm.lead",
            mutatedEnBytes,
            "crm-leads-en-roundtrip.xlsx",
            DataExchangeImportMode.Upsert
        );
        enReimport
            .Inspect.Sheets[0]
            .SuggestedMappings.Where(m => m.TargetFieldKey is not null)
            .Select(m => m.TargetFieldKey!)
            .Should()
            .Contain([
                "Title",
                "Email",
                "Phone",
                "EstimatedValue",
                "cf:club_tier",
                "cf:alt_phone",
                "cf:target_date",
                "cf:budget_cap",
            ]);
        enReimport.DryRun.CanExecute.Should().BeTrue();
        enReimport.DryRun.InvalidRows.Should().Be(0);
        enReimport.DryRun.EstimatedUpdates.Should().Be(2);
        enReimport.DryRun.EstimatedNewInserts.Should().Be(1);
        enReimport.Import.Status.Should().Be(DataTransferJobStatus.Completed);
        enReimport.Import.CommittedRows.Should().Be(3);
        enReimport.Import.UpdatedRows.Should().Be(2);
        enReimport.Import.CreatedRows.Should().Be(1);

        // Verify EN round-trip persistence in CRM & CustomFields DB
        var updatedLead1 = await h.CrmDb.Leads.AsNoTracking().SingleAsync(l => l.Id == lead1Id);
        updatedLead1.Phone.Should().Be("+201007654321");
        updatedLead1.EstimatedValue.Should().Be(88500.25m);

        var newLead = await h
            .CrmDb.Leads.AsNoTracking()
            .SingleAsync(l => l.Email == "khalid@zayedsports.ae");
        newLead.Title.Should().Be("Zayed Sports City / مدينة زايد الرياضية");
        newLead.Phone.Should().Be("+971501234567");
        newLead.EstimatedValue.Should().Be(210000.50m);

        var exportedCfAfterEn = await h.CfBridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [lead1Id, newLead.Id],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        exportedCfAfterEn[lead1Id]["cf:club_tier"].Should().Be("Platinum-Updated");
        exportedCfAfterEn[lead1Id]["cf:alt_phone"].Should().Be("+966559876543");
        exportedCfAfterEn[lead1Id]["cf:target_date"].Should().Be("2027-03-15");
        decimal.Parse(exportedCfAfterEn[lead1Id]["cf:budget_cap"]!, CultureInfo.InvariantCulture)
            .Should()
            .Be(195000.75m);

        exportedCfAfterEn[newLead.Id]["cf:club_tier"].Should().Be("Enterprise-UAE");
        exportedCfAfterEn[newLead.Id]["cf:alt_phone"].Should().Be("+201009998877");
        exportedCfAfterEn[newLead.Id]["cf:target_date"].Should().Be("2027-06-01");

        // 1B. Export AR with Id OMITTED/DESELECTED + cf:* custom fields
        IReadOnlyList<string> arSelectedNoId =
        [
            "Title",
            "Email",
            "Phone",
            "EstimatedValue",
            "Currency",
            "Status",
            "Notes",
            "cf:club_tier",
            "cf:alt_phone",
            "cf:target_date",
            "cf:budget_cap",
        ];

        var arExport = await h.Orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "crm.lead",
                Format: "xlsx",
                Locale: "ar",
                SelectedColumns: arSelectedNoId
            )
        );
        arExport.IsSuccess.Should().BeTrue(arExport.Error?.Message);

        VerifyStyledXlsxWorkbook(
            arExport.Value.Bytes,
            expectedSheetName: "Commercial Leads",
            isArabic: true,
            expectedHeaders:
            [
                "عنوان العميل المحتمل",
                "البريد الإلكتروني",
                "رقم الهاتف",
                "القيمة التقديرية",
                "العملة",
                "حالة العميل المحتمل",
                "ملاحظات",
                "تصنيف النادي",
                "هاتف بديل",
                "تاريخ الانضمام المستهدف",
                "سقف الميزانية",
            ],
            expectedColumnKeyMap: new Dictionary<string, string>
            {
                ["عنوان العميل المحتمل"] = "Title",
                ["البريد الإلكتروني"] = "Email",
                ["رقم الهاتف"] = "Phone",
                ["القيمة التقديرية"] = "EstimatedValue",
                ["تصنيف النادي"] = "cf:club_tier",
                ["هاتف بديل"] = "cf:alt_phone",
                ["تاريخ الانضمام المستهدف"] = "cf:target_date",
                ["سقف الميزانية"] = "cf:budget_cap",
            },
            expectedPhones: ["+201007654321", "+966501234567", "+971501234567", "+966559876543"],
            forbiddenRawGuids: [tenantId, lead1Id, lead2Id, newLead.Id, h.ActorUserId]
        );

        PersistEvidenceFile("crm-leads-ar-roundtrip.xlsx", arExport.Value.Bytes);

        // Simulate Excel user editing AR workbook under localized Arabic headers + adding an Arabic lead
        byte[] mutatedArBytes;
        using (var editMs = new MemoryStream(arExport.Value.Bytes))
        using (var wb = new XLWorkbook(editMs))
        {
            var ws = wb.Worksheet("Commercial Leads");
            var colMap = BuildHeaderColIndexMap(ws);

            var rowForLead2 = FindRowByCellValue(
                ws,
                colMap["البريد الإلكتروني"],
                "tariq.harbi@hilal.sa"
            );
            ws.Cell(rowForLead2, colMap["رقم الهاتف"]).Value = "+966501112233";
            ws.Cell(rowForLead2, colMap["القيمة التقديرية"]).Value = 175250.25m;
            ws.Cell(rowForLead2, colMap["تصنيف النادي"]).Value = "البلاتيني-المحدث";
            ws.Cell(rowForLead2, colMap["هاتف بديل"]).Value = "+201223334455";
            ws.Cell(rowForLead2, colMap["تاريخ الانضمام المستهدف"]).Value = new DateTime(
                2027,
                8,
                10
            );

            var newRowIdx = (ws.LastRowUsed()?.RowNumber() ?? 1) + 1;
            ws.Cell(newRowIdx, colMap["عنوان العميل المحتمل"]).Value = "أكاديمية النصر الرياضية";
            ws.Cell(newRowIdx, colMap["البريد الإلكتروني"]).Value = "academy@alnassr.sa";
            ws.Cell(newRowIdx, colMap["رقم الهاتف"]).Value = "+966554443322";
            ws.Cell(newRowIdx, colMap["القيمة التقديرية"]).Value = 320000.00m;
            ws.Cell(newRowIdx, colMap["العملة"]).Value = "SAR";
            ws.Cell(newRowIdx, colMap["حالة العميل المحتمل"]).Value = "New";
            ws.Cell(newRowIdx, colMap["ملاحظات"]).Value = "عميل مضاف من ملف الإكسل العربي";
            ws.Cell(newRowIdx, colMap["تصنيف النادي"]).Value = "الذهبي";
            ws.Cell(newRowIdx, colMap["هاتف بديل"]).Value = "+201112223344";
            ws.Cell(newRowIdx, colMap["تاريخ الانضمام المستهدف"]).Value = new DateTime(2027, 9, 1);
            ws.Cell(newRowIdx, colMap["سقف الميزانية"]).Value = 450000.50m;

            using var outMs = new MemoryStream();
            wb.SaveAs(outMs);
            mutatedArBytes = outMs.ToArray();
        }

        var arReimport = await InspectDryRunAndImportAsync(
            h.Orchestrator,
            "crm.lead",
            mutatedArBytes,
            "crm-leads-ar-roundtrip.xlsx",
            DataExchangeImportMode.Upsert
        );
        arReimport
            .Inspect.Sheets[0]
            .SuggestedMappings.Where(m => m.TargetFieldKey is not null)
            .Select(m => m.TargetFieldKey!)
            .Should()
            .Contain([
                "Title",
                "Email",
                "Phone",
                "EstimatedValue",
                "cf:club_tier",
                "cf:alt_phone",
                "cf:target_date",
                "cf:budget_cap",
            ]);
        arReimport.DryRun.CanExecute.Should().BeTrue();
        arReimport.DryRun.InvalidRows.Should().Be(0);
        arReimport.DryRun.EstimatedUpdates.Should().Be(3);
        arReimport.DryRun.EstimatedNewInserts.Should().Be(1);
        arReimport.Import.Status.Should().Be(DataTransferJobStatus.Completed);
        arReimport.Import.CommittedRows.Should().Be(4);
        arReimport.Import.UpdatedRows.Should().Be(3);
        arReimport.Import.CreatedRows.Should().Be(1);

        var updatedLead2 = await h.CrmDb.Leads.AsNoTracking().SingleAsync(l => l.Id == lead2Id);
        updatedLead2.Phone.Should().Be("+966501112233");
        updatedLead2.EstimatedValue.Should().Be(175250.25m);

        var arNewLead = await h
            .CrmDb.Leads.AsNoTracking()
            .SingleAsync(l => l.Email == "academy@alnassr.sa");
        arNewLead.Title.Should().Be("أكاديمية النصر الرياضية");
        arNewLead.Phone.Should().Be("+966554443322");

        var exportedCfAfterAr = await h.CfBridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [lead2Id, arNewLead.Id],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        exportedCfAfterAr[lead2Id]["cf:club_tier"].Should().Be("البلاتيني-المحدث");
        exportedCfAfterAr[lead2Id]["cf:alt_phone"].Should().Be("+201223334455");
        exportedCfAfterAr[lead2Id]["cf:target_date"].Should().Be("2027-08-10");
        exportedCfAfterAr[arNewLead.Id]["cf:club_tier"].Should().Be("الذهبي");
        exportedCfAfterAr[arNewLead.Id]["cf:alt_phone"].Should().Be("+201112223344");
        exportedCfAfterAr[arNewLead.Id]["cf:target_date"].Should().Be("2027-09-01");
        decimal.Parse(
                exportedCfAfterAr[arNewLead.Id]["cf:budget_cap"]!,
                CultureInfo.InvariantCulture
            )
            .Should()
            .Be(450000.50m);
    }

    [Fact]
    public async Task CrmOpportunity_ExportEditReimport_WithAndWithoutId_PreservesAmountsDatesAndCustomFields()
    {
        var tenantId = Guid.NewGuid();
        var h = BuildHarness(tenantId);

        await SeedOpportunityCustomFieldsAsync(h.CfDb, tenantId);

        var pipelineId = Guid.NewGuid();
        var discoveryStage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            StageKey = "default.discovery",
            LabelEn = "Discovery",
            LabelAr = "استكشاف",
            SortOrder = 1,
            ProbabilityPercent = 20,
        };
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            NameEn = "Default Sales Pipeline",
            NameAr = "مسار المبيعات الافتراضي",
            IsDefault = true,
            EntityType = "deal",
            Stages = [discoveryStage],
        };
        h.CrmDb.Pipelines.Add(pipeline);

        var partyId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        h.CrmDb.AccountPartyRefs.Add(
            new CrmAccountPartyRef
            {
                Id = accountId,
                TenantId = tenantId,
                PartyId = partyId,
                CommercialTierCode = "Enterprise",
                PreferredCurrencyCode = "SAR",
                OwnerUserId = h.ActorUserId,
                IsActive = true,
            }
        );

        var oppId = Guid.NewGuid();
        h.CrmDb.Opportunities.Add(
            new CrmOpportunity
            {
                Id = oppId,
                TenantId = tenantId,
                Title = "Al-Nassr Pitch Floodlights / كشافات ملعب النصر",
                AccountId = accountId,
                PartyId = partyId,
                PipelineId = pipelineId,
                StageId = discoveryStage.Id,
                StageKey = discoveryStage.StageKey,
                StageLabelEnSnapshot = discoveryStage.LabelEn,
                StageLabelArSnapshot = discoveryStage.LabelAr,
                OwnerUserId = h.ActorUserId,
                DealKind = DealKind.NewBusiness,
                EstimatedAmount = 420500.50m,
                CurrencyCode = "SAR",
                TargetCloseDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
                Status = OpportunityStatus.Open,
                SolutionFitConfirmed = true,
                DirectCreateRationale = "Annual stadium lighting tender",
                CreatedBy = h.ActorUserId,
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await h.CrmDb.SaveChangesAsync();

        await SeedCustomFieldValuesAsync(
            h.CfDb,
            tenantId,
            "crm.opportunity",
            oppId,
            new Dictionary<string, object?>
            {
                ["segment_code"] = "PRO-STADIUM",
                ["sponsor_phone"] = "+966501234567",
                ["kickoff_date"] = new DateOnly(2027, 2, 1),
                ["contract_months"] = 24m,
            }
        );

        // 2A. Export EN with Id selected
        var enOppExport = await h.Orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "crm.opportunity",
                Format: "xlsx",
                Locale: "en",
                SelectedColumns:
                [
                    "Id",
                    "Title",
                    "StageKey",
                    "DealKind",
                    "EstimatedAmount",
                    "CurrencyCode",
                    "ExpectedCloseDate",
                    "SolutionFitConfirmed",
                    "Rationale",
                    "cf:segment_code",
                    "cf:sponsor_phone",
                    "cf:kickoff_date",
                    "cf:contract_months",
                ]
            )
        );
        enOppExport.IsSuccess.Should().BeTrue(enOppExport.Error?.Message);

        VerifyStyledXlsxWorkbook(
            enOppExport.Value.Bytes,
            expectedSheetName: "Commercial Opportunities",
            isArabic: false,
            expectedHeaders:
            [
                "System ID",
                "Deal Title",
                "Pipeline Stage Key",
                "Deal Type",
                "Estimated Amount",
                "Currency",
                "Expected Close Date",
                "Summary / Rationale",
                "Solution Fit Confirmed",
                "Segment Code",
                "Sponsor Phone",
                "Kickoff Date",
                "Contract Term (Months)",
            ],
            expectedColumnKeyMap: new Dictionary<string, string>
            {
                ["System ID"] = "Id",
                ["Deal Title"] = "Title",
                ["Estimated Amount"] = "EstimatedAmount",
                ["Expected Close Date"] = "ExpectedCloseDate",
                ["Segment Code"] = "cf:segment_code",
                ["Sponsor Phone"] = "cf:sponsor_phone",
                ["Kickoff Date"] = "cf:kickoff_date",
                ["Contract Term (Months)"] = "cf:contract_months",
            },
            expectedPhones: ["+966501234567"],
            forbiddenRawGuids: [tenantId, oppId, accountId, partyId, pipelineId, h.ActorUserId]
        );

        // 2B. Export AR with Id OMITTED, mutate amount/date/custom fields, and re-import
        var arOppExport = await h.Orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "crm.opportunity",
                Format: "xlsx",
                Locale: "ar",
                SelectedColumns:
                [
                    "Title",
                    "StageKey",
                    "DealKind",
                    "EstimatedAmount",
                    "CurrencyCode",
                    "ExpectedCloseDate",
                    "SolutionFitConfirmed",
                    "cf:segment_code",
                    "cf:sponsor_phone",
                    "cf:kickoff_date",
                    "cf:contract_months",
                ]
            )
        );
        arOppExport.IsSuccess.Should().BeTrue(arOppExport.Error?.Message);

        VerifyStyledXlsxWorkbook(
            arOppExport.Value.Bytes,
            expectedSheetName: "Commercial Opportunities",
            isArabic: true,
            expectedHeaders:
            [
                "عنوان الصفقة",
                "مفتاح المرحلة",
                "نوع الصفقة",
                "القيمة التقديرية",
                "العملة",
                "تاريخ الإغلاق المتوقع",
                "تأكيد ملاءمة الحل",
                "رمز القطاع",
                "هاتف الراعي",
                "تاريخ البدء",
                "مدة العقد (أشهر)",
            ],
            expectedColumnKeyMap: new Dictionary<string, string>
            {
                ["عنوان الصفقة"] = "Title",
                ["القيمة التقديرية"] = "EstimatedAmount",
                ["تاريخ الإغلاق المتوقع"] = "ExpectedCloseDate",
                ["رمز القطاع"] = "cf:segment_code",
                ["هاتف الراعي"] = "cf:sponsor_phone",
                ["تاريخ البدء"] = "cf:kickoff_date",
                ["مدة العقد (أشهر)"] = "cf:contract_months",
            },
            expectedPhones: ["+966501234567"],
            forbiddenRawGuids: [tenantId, oppId, accountId, partyId, pipelineId, h.ActorUserId]
        );

        byte[] mutatedArOppBytes;
        using (var editMs = new MemoryStream(arOppExport.Value.Bytes))
        using (var wb = new XLWorkbook(editMs))
        {
            var ws = wb.Worksheet("Commercial Opportunities");
            var colMap = BuildHeaderColIndexMap(ws);

            ws.Cell(2, colMap["القيمة التقديرية"]).Value = 515750.25m;
            ws.Cell(2, colMap["تاريخ الإغلاق المتوقع"]).Value = new DateTime(2027, 4, 30);
            ws.Cell(2, colMap["رمز القطاع"]).Value = "ELITE-AR";
            ws.Cell(2, colMap["هاتف الراعي"]).Value = "+201001234567";
            ws.Cell(2, colMap["تاريخ البدء"]).Value = new DateTime(2027, 5, 15);
            ws.Cell(2, colMap["مدة العقد (أشهر)"]).Value = 36m;

            ws.Cell(3, colMap["عنوان الصفقة"]).Value = "صفقة تجهيز ملاعب البادل";
            ws.Cell(3, colMap["مفتاح المرحلة"]).Value = "default.discovery";
            ws.Cell(3, colMap["نوع الصفقة"]).Value = "Expansion";
            ws.Cell(3, colMap["القيمة التقديرية"]).Value = 185000.50m;
            ws.Cell(3, colMap["العملة"]).Value = "EGP";
            ws.Cell(3, colMap["تاريخ الإغلاق المتوقع"]).Value = new DateTime(2027, 7, 1);
            ws.Cell(3, colMap["تأكيد ملاءمة الحل"]).Value = "نعم";
            ws.Cell(3, colMap["رمز القطاع"]).Value = "PADEL-EG";
            ws.Cell(3, colMap["هاتف الراعي"]).Value = "+201229998877";
            ws.Cell(3, colMap["تاريخ البدء"]).Value = new DateTime(2027, 8, 1);
            ws.Cell(3, colMap["مدة العقد (أشهر)"]).Value = 12m;

            using var outMs = new MemoryStream();
            wb.SaveAs(outMs);
            mutatedArOppBytes = outMs.ToArray();
        }

        var oppReimport = await InspectDryRunAndImportAsync(
            h.Orchestrator,
            "crm.opportunity",
            mutatedArOppBytes,
            "crm-opportunities-ar-roundtrip.xlsx",
            DataExchangeImportMode.Upsert
        );
        oppReimport.DryRun.CanExecute.Should().BeTrue();
        oppReimport.DryRun.InvalidRows.Should().Be(0);
        oppReimport.Import.Status.Should().Be(DataTransferJobStatus.Completed);
        oppReimport.Import.CommittedRows.Should().Be(2);
        oppReimport.Import.UpdatedRows.Should().Be(1);
        oppReimport.Import.CreatedRows.Should().Be(1);

        var reloadedOpp = await h
            .CrmDb.Opportunities.AsNoTracking()
            .SingleAsync(o => o.Id == oppId);
        reloadedOpp.EstimatedAmount.Should().Be(515750.25m);
        reloadedOpp
            .TargetCloseDate.Should()
            .Be(new DateTime(2027, 4, 30, 0, 0, 0, DateTimeKind.Utc));

        var createdOpp = await h
            .CrmDb.Opportunities.AsNoTracking()
            .SingleAsync(o => o.Title == "صفقة تجهيز ملاعب البادل");
        createdOpp.EstimatedAmount.Should().Be(185000.50m);
        createdOpp.TargetCloseDate.Should().Be(new DateTime(2027, 7, 1, 0, 0, 0, DateTimeKind.Utc));
        createdOpp.SolutionFitConfirmed.Should().BeTrue();

        var cfAfter = await h.CfBridge.GetExportValuesBatchAsync(
            "crm.opportunity",
            "crm.opportunities",
            [oppId, createdOpp.Id],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        cfAfter[oppId]["cf:segment_code"].Should().Be("ELITE-AR");
        cfAfter[oppId]["cf:sponsor_phone"].Should().Be("+201001234567");
        cfAfter[oppId]["cf:kickoff_date"].Should().Be("2027-05-15");
        decimal.Parse(cfAfter[oppId]["cf:contract_months"]!, CultureInfo.InvariantCulture)
            .Should()
            .Be(36m);

        cfAfter[createdOpp.Id]["cf:segment_code"].Should().Be("PADEL-EG");
        cfAfter[createdOpp.Id]["cf:sponsor_phone"].Should().Be("+201229998877");
        cfAfter[createdOpp.Id]["cf:kickoff_date"].Should().Be("2027-08-01");
        decimal.Parse(cfAfter[createdOpp.Id]["cf:contract_months"]!, CultureInfo.InvariantCulture)
            .Should()
            .Be(12m);
    }

    [Fact]
    public async Task CrmLead_CsvExportAndStyledSummarySheet_EnforceUtf8BomAndFormulaNeutralization()
    {
        var tenantId = Guid.NewGuid();
        var h = BuildHarness(tenantId);
        await SeedLeadCustomFieldsAsync(h.CfDb, tenantId);

        var leadId = Guid.NewGuid();
        h.CrmDb.Leads.Add(
            new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                OwnerUserId = h.ActorUserId,
                Title = "Al-Zamalek Youth Hub / مركز شباب الزمالك",
                FirstName = "Karim",
                LastName = "Nabil",
                Email = "karim.nabil@zamalek.eg",
                Phone = "+201001234567",
                Source = "Website",
                EstimatedValue = 92500.50m,
                Currency = "EGP",
                Status = LeadStatus.New,
                Notes = "=CMD|' /C calc'!A0",
                CreatedBy = h.ActorUserId,
                CreatedAt = DateTime.UtcNow,
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await h.CrmDb.SaveChangesAsync();

        await SeedCustomFieldValuesAsync(
            h.CfDb,
            tenantId,
            "crm.lead",
            leadId,
            new Dictionary<string, object?>
            {
                ["club_tier"] = "@SUM(1+1)",
                ["alt_phone"] = "+966501234567",
                ["target_date"] = new DateOnly(2026, 12, 25),
                ["budget_cap"] = 110000.25m,
            }
        );

        // 3A. CSV export verification (UTF-8 BOM + CWE-1236 formula guard + zero raw Guid leak)
        var csvExport = await h.Orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "crm.lead",
                Format: "csv",
                Locale: "en",
                SelectedColumns:
                [
                    "Id",
                    "Title",
                    "Email",
                    "Phone",
                    "EstimatedValue",
                    "Currency",
                    "Notes",
                    "cf:club_tier",
                    "cf:alt_phone",
                    "cf:target_date",
                    "cf:budget_cap",
                ]
            )
        );
        csvExport.IsSuccess.Should().BeTrue(csvExport.Error?.Message);
        var csvBytes = csvExport.Value.Bytes;
        csvBytes.Length.Should().BeGreaterThan(3);
        csvBytes[0].Should().Be(0xEF);
        csvBytes[1].Should().Be(0xBB);
        csvBytes[2].Should().Be(0xBF);

        var csvText = Encoding.UTF8.GetString(csvBytes, 3, csvBytes.Length - 3);
        csvText.Should().Contain("\"'=CMD|' /C calc'!A0\"");
        csvText.Should().Contain("\"'@SUM(1+1)\"");
        csvText.Should().Contain("\"'+201001234567\"");
        csvText.Should().Contain("\"'+966501234567\"");
        csvText.Should().Contain("مركز شباب الزمالك");
        csvText.Should().NotContain(leadId.ToString());
        csvText.Should().NotContain(tenantId.ToString());
        RawGuidRegex().IsMatch(csvText).Should().BeFalse();

        PersistEvidenceFile("crm-leads-roundtrip.csv", csvBytes);

        // 3B. Optional Summary sheet verification via SpreadsheetStreamEngine.WriteStyledDataWorkbookAsync
        var leadProvider = new CrmLeadDataExchangeProvider(
            h.CrmDb,
            h.CurrentUser,
            new CrmRecordVisibilityPolicy(h.CrmDb),
            h.FlsResolver,
            h.IdEncryption
        );
        var desc = await leadProvider.GetDescriptorAsync(tenantId);
        var rows = leadProvider.ExportRowsAsync(
            new DataExchangeExportQuery(
                TenantId: tenantId,
                Search: null,
                SelectedColumns: ["Id", "Title", "Email", "Phone", "EstimatedValue"],
                Filters: null,
                RestrictedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            )
        );
        var summaryCols = desc
            .Columns.Where(c => c.Key is "Id" or "Title" or "Email" or "Phone" or "EstimatedValue")
            .ToList();

        using var summaryMs = new MemoryStream();
        await new SpreadsheetStreamEngine().WriteStyledDataWorkbookAsync(
            summaryMs,
            Core.Application.Documents.DocumentFormat.Xlsx,
            "Commercial Leads",
            summaryCols,
            rows,
            DocumentBrandContext.CreateScripeDefault("en", "Al-Ahly SC"),
            entityKey: "crm.lead",
            summaryKpis:
            [
                new ReportKpiCard("Active Leads", "1"),
                new ReportKpiCard("Total Pipeline Value", "92,500.50 EGP"),
            ]
        );

        summaryMs.Position = 0;
        using var doc = SpreadsheetDocument.Open(summaryMs, isEditable: false);
        new OpenXmlValidator().Validate(doc).Should().BeEmpty();
        var sheetNames = doc.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>()
            .Select(s => s.Name?.Value)
            .ToList();
        sheetNames.Should().Contain("Commercial Leads");
        sheetNames.Should().Contain("Summary");
        sheetNames.Should().Contain("_scripe_meta");
    }

    [Fact]
    public async Task CrmProviders_UpdateMode_ResolvesEncryptedIdAndExternalKey()
    {
        var tenantId = Guid.NewGuid();
        var h = BuildHarness(tenantId);
        var leadProvider = new CrmLeadDataExchangeProvider(
            h.CrmDb,
            h.CurrentUser,
            new CrmRecordVisibilityPolicy(h.CrmDb),
            h.FlsResolver,
            h.IdEncryption
        );

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OwnerUserId = h.ActorUserId,
            Title = "Encrypted Id Lead",
            Email = "enc.lead@club.test",
            Phone = "+201001234567",
            Source = "Website",
            Status = LeadStatus.New,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        h.CrmDb.Leads.Add(lead);
        await h.CrmDb.SaveChangesAsync();

        var encryptedId = h.IdEncryption.Encrypt(lead.Id);
        var updateCtx = new DataExchangeExecutionContext(
            TenantId: tenantId,
            ActorUserId: h.ActorUserId,
            JobId: Guid.NewGuid(),
            Mode: DataExchangeImportMode.Update,
            MappedFields: new HashSet<string>(["Phone"], StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

        var row = new DataExchangeRowPayload(
            "Commercial Leads",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Id"] = encryptedId,
                ["Phone"] = "+966501234567",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );

        (await leadProvider.ValidateRowAsync(row, updateCtx)).Should().BeEmpty();
        var result = await leadProvider.ExecuteChunkAsync([row], updateCtx);
        result.Outcomes.Should().ContainSingle(o => o.Success && o.EntityId == lead.Id);

        (await h.CrmDb.Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id))
            .Phone.Should()
            .Be("+966501234567");
    }

    private static void VerifyStyledXlsxWorkbook(
        byte[] bytes,
        string expectedSheetName,
        bool isArabic,
        IReadOnlyList<string> expectedHeaders,
        IReadOnlyDictionary<string, string> expectedColumnKeyMap,
        IReadOnlyList<string> expectedPhones,
        IReadOnlyList<Guid> forbiddenRawGuids
    )
    {
        using (var doc = SpreadsheetDocument.Open(new MemoryStream(bytes, writable: false), false))
        {
            var validationErrors = new OpenXmlValidator().Validate(doc).ToList();
            validationErrors
                .Should()
                .BeEmpty("exported XLSX must pass OpenXmlValidator with zero errors");

            var wbPart = doc.WorkbookPart!;
            var dataSheet = wbPart
                .Workbook.Sheets!.Elements<Sheet>()
                .Single(s => s.Name == expectedSheetName);
            var wsPart = (WorksheetPart)wbPart.GetPartById(dataSheet.Id!.Value!);

            var sheetView = wsPart.Worksheet.SheetViews!.Elements<SheetView>().Single();
            if (isArabic)
                sheetView.RightToLeft?.Value.Should().BeTrue();
            else
                (sheetView.RightToLeft?.Value ?? false).Should().BeFalse();

            sheetView.Elements<Pane>().Single().State?.Value.Should().Be(PaneStateValues.Frozen);
            wsPart.Worksheet.Elements<Columns>().Should().ContainSingle();
            wsPart.Worksheet.Elements<AutoFilter>().Should().ContainSingle();

            var metaSheet = wbPart
                .Workbook.Sheets!.Elements<Sheet>()
                .Single(s => s.Name == "_scripe_meta");
            metaSheet.State?.Value.Should().Be(SheetStateValues.VeryHidden);
        }

        using var wb = new XLWorkbook(new MemoryStream(bytes, writable: false));
        var ws = wb.Worksheet(expectedSheetName);
        var actualHeaders = Enumerable
            .Range(1, expectedHeaders.Count)
            .Select(c => ws.Cell(1, c).GetString())
            .ToList();
        actualHeaders.Should().Equal(expectedHeaders.ToArray());

        for (var c = 1; c <= expectedHeaders.Count; c++)
        {
            var cell = ws.Cell(1, c);
            cell.Style.Font.Bold.Should().BeTrue();
            cell.Style.Font.FontColor.Color.ToArgb()
                .Should()
                .Be(System.Drawing.Color.White.ToArgb());
            cell.Style.Fill.BackgroundColor.Color.ToArgb()
                .Should()
                .Be(System.Drawing.Color.FromArgb(0x0B, 0x0D, 0x10).ToArgb());
        }

        // Verify '+' phone cells have ZERO literal apostrophe and stay @ Text
        var allCellText = new List<string>();
        foreach (var sheet in wb.Worksheets)
        {
            foreach (var cell in sheet.CellsUsed())
            {
                var val = cell.GetString();
                allCellText.Add(val);
                if (expectedPhones.Contains(val, StringComparer.Ordinal))
                {
                    val.StartsWith('\'').Should().BeFalse();
                    cell.Style.IncludeQuotePrefix.Should().BeFalse();
                    cell.Style.NumberFormat.NumberFormatId.Should().Be(49);
                }
            }
        }

        foreach (var phone in expectedPhones)
        {
            allCellText.Should().Contain(phone);
        }

        // Verify ZERO raw internal entity Guids leaked in ANY cell, sheet, or _scripe_meta
        foreach (var forbidden in forbiddenRawGuids)
        {
            var guidStr = forbidden.ToString();
            allCellText
                .Should()
                .NotContain(s => s.Contains(guidStr, StringComparison.OrdinalIgnoreCase));
        }

        allCellText
            .Should()
            .NotContain(s =>
                s.Contains(
                    DataExchangeInternalKeys.InternalKeyPrefix,
                    StringComparison.OrdinalIgnoreCase
                )
            );
        allCellText.Should().NotContain(s => RawGuidRegex().IsMatch(s));

        // Verify _scripe_meta ColumnKeyMap contains expected localized header -> canonical key entries
        var metaWs = wb.Worksheet("_scripe_meta");
        var metaHeaderMap = BuildHeaderColIndexMap(metaWs);
        var colKeyMapJson = metaWs.Cell(2, metaHeaderMap["ColumnKeyMap"]).GetString();
        var colKeyMap = JsonSerializer.Deserialize<Dictionary<string, string>>(colKeyMapJson)!;
        foreach (var (localizedHeader, canonicalKey) in expectedColumnKeyMap)
        {
            colKeyMap.Should().ContainKey(localizedHeader);
            colKeyMap[localizedHeader].Should().Be(canonicalKey);
        }
    }

    private static async Task<(
        DataExchangeInspectResponseDto Inspect,
        DataExchangeDryRunResponseDto DryRun,
        DataExchangeExecuteImportResponseDto Import
    )> InspectDryRunAndImportAsync(
        DataExchangeOrchestrator orchestrator,
        string entityKey,
        byte[] xlsxBytes,
        string fileName,
        DataExchangeImportMode mode
    )
    {
        using var stream = new MemoryStream(xlsxBytes, writable: false);
        var inspect = await orchestrator.InspectUploadAsync(
            entityKey,
            stream,
            fileName,
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

        var mappings = inspect
            .Value.Sheets[0]
            .SuggestedMappings.Where(m => !string.IsNullOrWhiteSpace(m.TargetFieldKey))
            .Select(m => new DataExchangeColumnMapping(m.SourceColumnHeader, m.TargetFieldKey!))
            .ToList();

        var dryRun = await orchestrator.DryRunAsync(
            new DataExchangeDryRunRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                EntityKey: entityKey,
                IsMultiSheet: false,
                Mode: mode,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );
        dryRun.IsSuccess.Should().BeTrue(dryRun.Error?.Message);

        var import = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: fileName,
                EntityKey: entityKey,
                IsMultiSheet: false,
                Mode: mode,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );
        import.IsSuccess.Should().BeTrue(import.Error?.Message);

        return (inspect.Value, dryRun.Value, import.Value);
    }

    private static Dictionary<string, int> BuildHeaderColIndexMap(IXLWorksheet ws)
    {
        var lastCol = ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 1; c <= lastCol; c++)
        {
            var header = ws.Cell(1, c).GetString().Trim();
            if (!string.IsNullOrEmpty(header))
                map[header] = c;
        }
        return map;
    }

    private static int FindRowByCellValue(IXLWorksheet ws, int colIndex, string expectedValue)
    {
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= lastRow; r++)
        {
            if (
                string.Equals(
                    ws.Cell(r, colIndex).GetString().Trim(),
                    expectedValue,
                    StringComparison.OrdinalIgnoreCase
                )
            )
                return r;
        }
        throw new InvalidOperationException(
            $"Row with value '{expectedValue}' not found in column {colIndex}."
        );
    }

    private static void PersistEvidenceFile(string fileName, byte[] bytes)
    {
        if (!OperatingSystem.IsWindows())
            return;

        var parent = Path.GetDirectoryName(EvidenceRootDirectory);
        if (parent is null || !Directory.Exists(parent))
            return;

        Directory.CreateDirectory(EvidenceRootDirectory);
        File.WriteAllBytes(Path.Combine(EvidenceRootDirectory, fileName), bytes);
    }

    private static async Task SeedLeadCustomFieldsAsync(
        PostgreSqlCustomFieldsDbContext cfDb,
        Guid tenantId
    )
    {
        cfDb.CustomFields.AddRange(
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "club_tier",
                LabelEn = "Club Tier",
                LabelAr = "تصنيف النادي",
                ValueType = CustomFieldValueType.Text,
                IsActive = true,
                SortOrder = 1,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "alt_phone",
                LabelEn = "Alternate Phone",
                LabelAr = "هاتف بديل",
                ValueType = CustomFieldValueType.Phone,
                IsActive = true,
                SortOrder = 2,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "target_date",
                LabelEn = "Target Onboarding Date",
                LabelAr = "تاريخ الانضمام المستهدف",
                ValueType = CustomFieldValueType.Date,
                IsActive = true,
                SortOrder = 3,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "budget_cap",
                LabelEn = "Budget Cap",
                LabelAr = "سقف الميزانية",
                ValueType = CustomFieldValueType.Number,
                IsActive = true,
                SortOrder = 4,
            }
        );
        await cfDb.SaveChangesAsync();
    }

    private static async Task SeedOpportunityCustomFieldsAsync(
        PostgreSqlCustomFieldsDbContext cfDb,
        Guid tenantId
    )
    {
        cfDb.CustomFields.AddRange(
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.opportunity",
                Key = "segment_code",
                LabelEn = "Segment Code",
                LabelAr = "رمز القطاع",
                ValueType = CustomFieldValueType.Text,
                IsActive = true,
                SortOrder = 1,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.opportunity",
                Key = "sponsor_phone",
                LabelEn = "Sponsor Phone",
                LabelAr = "هاتف الراعي",
                ValueType = CustomFieldValueType.Phone,
                IsActive = true,
                SortOrder = 2,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.opportunity",
                Key = "kickoff_date",
                LabelEn = "Kickoff Date",
                LabelAr = "تاريخ البدء",
                ValueType = CustomFieldValueType.Date,
                IsActive = true,
                SortOrder = 3,
            },
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.opportunity",
                Key = "contract_months",
                LabelEn = "Contract Term (Months)",
                LabelAr = "مدة العقد (أشهر)",
                ValueType = CustomFieldValueType.Number,
                IsActive = true,
                SortOrder = 4,
            }
        );
        await cfDb.SaveChangesAsync();
    }

    private static async Task SeedCustomFieldValuesAsync(
        PostgreSqlCustomFieldsDbContext cfDb,
        Guid tenantId,
        string entityTypeKey,
        Guid ownerId,
        IReadOnlyDictionary<string, object?> valuesByKey
    )
    {
        var defs = await cfDb
            .CustomFields.Where(d => d.TenantId == tenantId && d.EntityTypeKey == entityTypeKey)
            .ToDictionaryAsync(d => d.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in valuesByKey)
        {
            var def = defs[key];
            var row = new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = entityTypeKey,
                OwnerEntityId = ownerId,
                CustomFieldId = def.Id,
            };

            switch (value)
            {
                case string s:
                    row.ValueText = s;
                    break;
                case decimal dec:
                    row.ValueNumber = dec;
                    break;
                case DateOnly d:
                    row.ValueDateOnly = d;
                    break;
            }

            cfDb.CustomFieldValues.Add(row);
        }

        await cfDb.SaveChangesAsync();
    }

    private sealed record RoundTripHarness(
        Guid TenantId,
        Guid ActorUserId,
        ICurrentUser CurrentUser,
        IIdEncryptionService IdEncryption,
        IRestrictedFieldsResolver FlsResolver,
        PostgreSqlCRMDbContext CrmDb,
        PostgreSqlDataTransferDbContext DtDb,
        PostgreSqlCustomFieldsDbContext CfDb,
        CustomFieldBatchDataExchangeBridge CfBridge,
        DataExchangeOrchestrator Orchestrator
    );

    private static RoundTripHarness BuildHarness(Guid tenantId)
    {
        var currentUser = new RoundTripTestCurrentUser(tenantId);
        var dbOpts = new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" };

        var crmDb = new PostgreSqlCRMDbContext(
            new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
                .UseInMemoryDatabase($"crm-rt-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );
        var dtDb = new PostgreSqlDataTransferDbContext(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase($"dt-rt-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );
        var cfDb = new PostgreSqlCustomFieldsDbContext(
            new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
                .UseInMemoryDatabase($"cf-rt-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );

        var idEncryption = new IdEncryptionService(
            Options.Create(new IdEncryptionOptions { Key = "scripe-crm-roundtrip-aes-256-key!" })
        );
        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
        var pipelineRepo = new CrmPipelineRepository(crmDb);
        var partyRead = Substitute.For<ICrmPartyReadService>();
        partyRead
            .GetPartySummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromResult<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>>(
                    new Dictionary<Guid, CrmPartyMaskedSummaryDto>()
                )
            );
        partyRead
            .ResolvePartyIdsBatchAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromResult<CrmPartyBatchMatchResult?>(
                    new CrmPartyBatchMatchResult(
                        new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
                        new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    )
                )
            );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        IEntityDataExchangeProvider[] providers =
        [
            new CrmLeadDataExchangeProvider(
                crmDb,
                currentUser,
                visibilityPolicy,
                flsResolver,
                idEncryption
            ),
            new CrmOpportunityDataExchangeProvider(
                crmDb,
                pipelineRepo,
                partyRead,
                featureChecker,
                currentUser,
                visibilityPolicy,
                flsResolver,
                idEncryption
            ),
        ];

        var entityTypes = new EntityTypeRegistry();
        new CrmEntityTypeCatalog().Register(entityTypes);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<IReadOnlyList<Guid>?>(_ => new List<Guid> { tenantId });

        var lookupRegistry = new EntityLookupRegistry(
            [
                new CrmEntityLookupProvider(
                    crmDb,
                    partyRead,
                    flsResolver,
                    currentUser,
                    visibilityPolicy
                ),
            ],
            entityTypes,
            currentUser,
            dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));

        var valueRegistry = new ValueTypeHandlerRegistry([
            new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(localizer),
            new BooleanValueTypeHandler(localizer),
            new DateValueTypeHandler(localizer),
            new SelectValueTypeHandler(localizer),
            new PhoneValueTypeHandler(localizer),
        ]);

        var cfRestrictions = Substitute.For<ICustomFieldRestrictionResolver>();
        cfRestrictions
            .ResolveStrictAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                (true, (IReadOnlySet<string>)new HashSet<string>(StringComparer.OrdinalIgnoreCase))
            );

        var cfBridge = new CustomFieldBatchDataExchangeBridge(
            new CustomFieldRepository(cfDb),
            new CustomFieldValueRepository(cfDb),
            cfRestrictions,
            valueRegistry,
            new CustomFieldsUnitOfWork(cfDb),
            currentUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance
        );

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => new QuotaReservationLeaseResult(
                true,
                Guid.NewGuid(),
                ci.ArgAt<int>(2),
                1000,
                -1,
                null
            ));

        var orchestrator = new DataExchangeOrchestrator(
            dtDb,
            providers,
            new SpreadsheetStreamEngine(),
            new InMemoryBlobStorage(),
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            cfBridge,
            entityTypes,
            lookupRegistry,
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            idEncryption: idEncryption
        );

        return new RoundTripHarness(
            tenantId,
            currentUser.Id!.Value,
            currentUser,
            idEncryption,
            flsResolver,
            crmDb,
            dtDb,
            cfDb,
            cfBridge,
            orchestrator
        );
    }

    private sealed class RoundTripTestCurrentUser(Guid tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "crm-roundtrip-tester";
        public bool IsAuthenticated => true;
        public bool IsAdmin => true;
        public bool IsSuperAdmin => false;
        public bool IsSystemProtectedAdmin => true;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => tenantId;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["Admin"];
        public IEnumerable<string> Permissions => [];
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "CrmRoundTripTest";

        public bool HasPermission(string permission) => true;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        private readonly Dictionary<(string Container, string FileName), byte[]> _store = new();

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            _store[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) =>
            _store.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.Remove((container, fileName)));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"memory://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.ContainsKey((container, fileName)));
    }
}
