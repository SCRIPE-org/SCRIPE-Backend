using System.Collections.Generic;
using System.Linq;
using Academy.Infrastructure;
using Analytics.Infrastructure;
using CatalogPricing.Infrastructure;
using Communication.Infrastructure;
using Compliance.Infrastructure;
using Core.Application;
using CRM.Infrastructure;
using CustomFields.Infrastructure;
using DataTransfer.Infrastructure;
using Entitlements.Infrastructure;
using Finance.Infrastructure;
using Hrms.Infrastructure;
using Identity.Application;
using Identity.Infrastructure;
using Integrations.Infrastructure;
using Marketplace.Infrastructure;
using Media.Infrastructure;
using Microsoft.Extensions.Configuration;
using OrganizationCore.Infrastructure;
using PartyKernel.Infrastructure;
using Plugins.Infrastructure;
using SportsCore.Infrastructure;
using Venue.Infrastructure;
using WorkManagement.Infrastructure;

namespace API.Extensions;

/// <summary>
/// Conditional module registration for monolith and server-role deployment modes.
///
/// MODULE_NAME env var controls which server role loads:
///   - Not set / empty -> Monolith: all modules load
///   - "Gateway"       -> Gateway server role: no business modules, YARP proxy only
///   - "Identity"      -> Identity server role; may load Identity + Entitlements services by ServerRoles config
///   - "Auth"          -> Auth server role; may load Identity + Entitlements services by ServerRoles config
///   - "Entitlements"  -> Entitlements server role only
///   - "Compliance"    -> Compliance server role only
///   - "Plugins"       -> Plugins server role only
///   - "Marketplace"   -> Marketplace server role only
///
/// IMPORTANT: The scripe CLI (new-module / remove-module) auto-wires this file.
/// The CLI pattern-matches on:
///   1. "using {Module}.Infrastructure;" imports at the top
///   2. "if (isMonolith || moduleName.Equals(..." conditional blocks
///   3. "builder.Services.AddCoreApplication(" as the insertion anchor
/// Do NOT change these patterns without updating the CLI accordingly.
/// </summary>
public static class ModuleRegistration
{
    /// <summary>
    /// Registers active modules for the current MODULE_NAME server role.
    /// </summary>
    public static void RegisterModules(this WebApplicationBuilder builder)
    {
        // ═══════════════════════════════════════════════════════════
        // Module Registration (conditional by server role)
        // ═══════════════════════════════════════════════════════════
        var rawModuleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
        var moduleName = new DynamicModuleName(rawModuleName, builder.Configuration);
        var isMonolith = string.IsNullOrEmpty(rawModuleName);

        // Collect active application assembly markers for generated mediator
        // registration, mapper catalogs, validators, and diagnostics coverage.
        // Keep this list in step with the conditional module registrations below.
        var mediatorAssemblies = new List<Type> { typeof(ModuleRegistration) };

        // Cross-module DI guard inputs. A handler with a REQUIRED constructor dependency on
        // another module's interface resolves fine in monolith (every module registers) but
        // throws a DI resolution failure at first request -- not at startup -- when the two
        // modules land in different MODULE_NAME processes. Fail loud below instead, naming the
        // missing module, before any traffic can hit it.
        var identityActive =
            isMonolith || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase);
        var customFieldsActive =
            isMonolith || moduleName.Equals("CustomFields", StringComparison.OrdinalIgnoreCase);
        var venueActive =
            isMonolith || moduleName.Equals("Venue", StringComparison.OrdinalIgnoreCase);
        var partyKernelActive =
            isMonolith || moduleName.Equals("PartyKernel", StringComparison.OrdinalIgnoreCase);
        var organizationCoreActive =
            isMonolith || moduleName.Equals("OrganizationCore", StringComparison.OrdinalIgnoreCase);
        var mediaActive =
            isMonolith || moduleName.Equals("Media", StringComparison.OrdinalIgnoreCase);
        var hrmsActive =
            isMonolith || moduleName.Equals("Hrms", StringComparison.OrdinalIgnoreCase);
        var financeActive =
            isMonolith || moduleName.Equals("Finance", StringComparison.OrdinalIgnoreCase);
        var catalogPricingActive =
            isMonolith || moduleName.Equals("CatalogPricing", StringComparison.OrdinalIgnoreCase);
        var crmActive = isMonolith || moduleName.Equals("CRM", StringComparison.OrdinalIgnoreCase);
        var academyActive =
            isMonolith || moduleName.Equals("Academy", StringComparison.OrdinalIgnoreCase);
        var sportsCoreActive =
            isMonolith
            || moduleName.Equals("SportsCore", StringComparison.OrdinalIgnoreCase)
            || academyActive;

        if (identityActive != customFieldsActive)
        {
            throw new InvalidOperationException(
                "FATAL: Identity and CustomFields modules must be deployed together. "
                    + "Identity.Application's AssignPermissionsToRoleCommandHandler/SetGroupRestrictionsCommandHandler require "
                    + "CustomFields' ICustomFieldRequiredFieldsQuery, and CustomFields.Application's CreateCustomFieldCommandHandler/"
                    + "UpdateCustomFieldCommandHandler require Identity's IFieldRestrictionQuery -- both are field-level security "
                    + "guards, so running with only one side present would silently drop a security check instead of failing loud. "
                    + $"Currently active: Identity={identityActive}, CustomFields={customFieldsActive}. Add the missing module to "
                    + $"Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (customFieldsActive && !mediaActive)
        {
            throw new InvalidOperationException(
                "FATAL: CustomFields module is active but Media is not. "
                    + "CustomFields.Application's FileValueTypeHandler/ImageValueTypeHandler require Media's "
                    + "IMediaFileOwnershipReader -- registered only by AddMediaModule -- to enforce the owner-pair "
                    + "fence that stops a File/Image custom field from referencing a media row owned by another "
                    + "record or tenant, so running without Media would drop a tenant-isolation check rather than "
                    + "merely lose a feature. Nor would it degrade quietly: ValueTypeHandlerRegistry is built from "
                    + "IEnumerable<IValueTypeHandler>, so the unresolvable port breaks EVERY custom-field read and "
                    + "write at first request, not just the two media value types. "
                    + $"Currently active: CustomFields={customFieldsActive}, Media={mediaActive}. Add \"Media\" to "
                    + $"Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (venueActive && !partyKernelActive)
        {
            throw new InvalidOperationException(
                "FATAL: Venue module is active but PartyKernel is not. "
                    + "CreateBookingDraftCommandHandler requires PartyKernel's IPartyReader to validate the booking's party id "
                    + $"fail-closed. Add \"PartyKernel\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (venueActive && !organizationCoreActive)
        {
            throw new InvalidOperationException(
                "FATAL: Venue module is active but OrganizationCore is not. "
                    + "CreateVenueProfileCommandHandler requires OrganizationCore's ISiteReader to validate the venue's site id "
                    + $"fail-closed. Add \"OrganizationCore\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (catalogPricingActive && !venueActive)
        {
            throw new InvalidOperationException(
                "FATAL: CatalogPricing module is active but Venue is not. "
                    + "CatalogPricingOperationalScopeGuard requires Venue's IFacilityResourceProfileReader. "
                    + $"Add \"Venue\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (financeActive && !catalogPricingActive)
        {
            throw new InvalidOperationException(
                "FATAL: Finance module is active but CatalogPricing is not. "
                    + "MaterializeReservationReceivableHandler requires CatalogPricing's IPriceSnapshotFinanceReader. "
                    + $"Add \"CatalogPricing\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (financeActive && !venueActive)
        {
            throw new InvalidOperationException(
                "FATAL: Finance module is active but Venue is not. "
                    + "FinanceOperationalScopeGuard requires Venue's IFacilityResourceProfileReader. "
                    + $"Add \"Venue\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (crmActive && !partyKernelActive)
        {
            throw new InvalidOperationException(
                "FATAL: CRM module is active but PartyKernel is not. "
                    + "CRM requires PartyKernel services for party reference and synchronization fail-closed. "
                    + $"Add \"PartyKernel\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !sportsCoreActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but SportsCore is not. "
                    + "Academy requires SportsCore's ISportsCoreContract fail-closed. "
                    + $"Add \"SportsCore\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !partyKernelActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but PartyKernel is not. "
                    + "Academy athlete/guardian registration requires PartyKernel's IPartyKernelContract fail-closed. "
                    + $"Add \"PartyKernel\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !organizationCoreActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but OrganizationCore is not. "
                    + "Academy session scheduling requires OrganizationCore's IBranchOperationsReader fail-closed. "
                    + $"Add \"OrganizationCore\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (hrmsActive && !organizationCoreActive)
        {
            throw new InvalidOperationException(
                "FATAL: Hrms module is active but OrganizationCore is not. "
                    + "Hrms requires OrganizationCore's IBranchReader and IDepartmentReader fail-closed. "
                    + $"Add \"OrganizationCore\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !hrmsActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but Hrms is not. "
                    + "Academy coaching/roster/session workflows require Hrms's IStaffReader fail-closed. "
                    + $"Add \"Hrms\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !catalogPricingActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but CatalogPricing is not. "
                    + "Academy governed enrollment requires CatalogPricing's ICatalogPricingContract fail-closed. "
                    + $"Add \"CatalogPricing\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (academyActive && !financeActive)
        {
            throw new InvalidOperationException(
                "FATAL: Academy module is active but Finance is not. "
                    + "Academy enrollment billing and fee receivables require Finance's IFinanceContract fail-closed. "
                    + $"Add \"Finance\" to Architecture:ServerRoles:{rawModuleName}:Services, or run monolith."
            );
        }

        if (isMonolith || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(global::Identity.Application.DependencyInjection));
            builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);
        }

        if (isMonolith || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Entitlements.Application.DependencyInjection));
            mediatorAssemblies.Add(typeof(Entitlements.Infrastructure.DependencyInjection)); // Billing handlers live in Infrastructure (DbContext access)
            builder.Services.AddEntitlementsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Compliance", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Compliance.Application.DependencyInjection));
            builder.Services.AddComplianceModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Plugins", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Plugins.Application.DependencyInjection));
            builder.Services.AddPluginsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Marketplace", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Marketplace.Application.DependencyInjection));
            builder.Services.AddMarketplaceModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Communication", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Communication.Application.DependencyInjection));
            builder.Services.AddCommunicationModule(builder.Configuration, builder.Environment);
        }

        if (isMonolith || moduleName.Equals("Integrations", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Integrations.Application.DependencyInjection));
            builder.Services.AddIntegrationsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Media", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Media.Application.DependencyInjection));
            builder.Services.AddMediaModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("OrganizationCore", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(OrganizationCore.Application.DependencyInjection));
            builder.Services.AddOrganizationCoreModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("PartyKernel", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(PartyKernel.Application.DependencyInjection));
            builder.Services.AddPartyKernelModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Hrms", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Hrms.Application.DependencyInjection));
            builder.Services.AddHrmsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("CustomFields", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(CustomFields.Application.DependencyInjection));
            builder.Services.AddCustomFieldsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("WorkManagement", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(WorkManagement.Application.DependencyInjection));
            builder.Services.AddWorkManagementModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Analytics", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Analytics.Application.DependencyInjection));
            builder.Services.AddAnalyticsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Venue", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Venue.Application.DependencyInjection));
            builder.Services.AddVenueModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("CatalogPricing", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(CatalogPricing.Application.DependencyInjection));
            builder.Services.AddCatalogPricingModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Finance", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Finance.Application.DependencyInjection));
            builder.Services.AddFinanceModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("CRM", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(CRM.Application.DependencyInjection));
            builder.Services.AddCRMModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("DataTransfer", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(DataTransfer.Application.DependencyInjection));
            builder.Services.AddDataTransferModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Academy", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Academy.Application.DependencyInjection));
            builder.Services.AddAcademyModule(builder.Configuration);
        }

        if (
            isMonolith
            || moduleName.Equals("SportsCore", StringComparison.OrdinalIgnoreCase)
            || moduleName.Equals("Academy", StringComparison.OrdinalIgnoreCase)
        )
        {
            mediatorAssemblies.Add(typeof(SportsCore.Application.DependencyInjection));
            builder.Services.AddSportsCoreModule(builder.Configuration);
        }

        // Register Core Application after all active module services. Its generated
        // registrations consume mediatorAssemblies, and its diagnostics snapshot must
        // observe those handlers and generated mapper metadata.
        builder.Services.AddCoreApplication(builder.Configuration, mediatorAssemblies.ToArray());
        builder.Services.AddScoped<
            AstraFlow.Mediator.IPublisher,
            AstraFlow.OpenTelemetry.AstraFlowTelemetryPublisher
        >();
    }
}

/// <summary>
/// Helper class to resolve configured DI services for the current server role dynamically.
/// </summary>
public class DynamicModuleName
{
    private readonly string _rawName;
    private readonly List<string> _activeServices = new();

    public DynamicModuleName(string rawName, IConfiguration configuration)
    {
        _rawName = rawName;

        if (string.IsNullOrEmpty(rawName))
            return;

        // Get configured list of active services under ServerRoles config
        var servicesSection = configuration.GetSection(
            $"Architecture:ServerRoles:{rawName}:Services"
        );
        if (servicesSection.Exists())
        {
            _activeServices.AddRange(servicesSection.GetChildren().Select(s => s.Value!));
        }
        else
        {
            // Fallback for default roles or missing config key
            _activeServices.Add(rawName);
            if (
                rawName.Equals("Identity", StringComparison.OrdinalIgnoreCase)
                || rawName.Equals("Auth", StringComparison.OrdinalIgnoreCase)
            )
            {
                // Identity and Auth roles default to loading Identity, Entitlements,
                // CustomFields, and Media -- Identity's role/group-permission handlers require
                // CustomFields' ICustomFieldRequiredFieldsQuery (field-level security guard), see the
                // Identity/CustomFields DI guard in RegisterModules.
                _activeServices.Add("Identity");
                _activeServices.Add("Entitlements");
                _activeServices.Add("CustomFields");
                // Pulling in CustomFields pulls in its own required dependency: FileValueTypeHandler
                // and ImageValueTypeHandler require Media's IMediaFileOwnershipReader (the File/Image
                // owner-pair fence), see the CustomFields/Media DI guard in RegisterModules.
                _activeServices.Add("Media");
            }
            else if (rawName.Equals("CustomFields", StringComparison.OrdinalIgnoreCase))
            {
                // CustomFields' handlers require Identity's IFieldRestrictionQuery (the other
                // half of the same field-level security guard).
                _activeServices.Add("Identity");
                // FileValueTypeHandler/ImageValueTypeHandler require Media's IMediaFileOwnershipReader
                // (the File/Image owner-pair fence).
                _activeServices.Add("Media");
            }
            else if (rawName.Equals("Venue", StringComparison.OrdinalIgnoreCase))
            {
                // CreateBookingDraftCommandHandler requires PartyKernel's IPartyReader.
                _activeServices.Add("PartyKernel");
                // CreateVenueProfileCommandHandler requires OrganizationCore's ISiteReader.
                _activeServices.Add("OrganizationCore");
            }
            else if (rawName.Equals("CatalogPricing", StringComparison.OrdinalIgnoreCase))
            {
                // CatalogPricingOperationalScopeGuard requires Venue's IFacilityResourceProfileReader.
                _activeServices.Add("Venue");
            }
            else if (rawName.Equals("Finance", StringComparison.OrdinalIgnoreCase))
            {
                // MaterializeReservationReceivableHandler requires CatalogPricing's IPriceSnapshotFinanceReader.
                _activeServices.Add("CatalogPricing");
                // FinanceOperationalScopeGuard requires Venue's IFacilityResourceProfileReader.
                _activeServices.Add("Venue");
            }
        }
    }

    public bool Equals(string? other, StringComparison comparisonType)
    {
        if (other == null)
            return false;

        // Match if raw name matches (compatibility/exact match)
        if (other.Equals(_rawName, comparisonType))
            return true;

        // Match if the target service module is active under this ServerRole
        return _activeServices.Contains(other, StringComparer.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj)
    {
        if (obj is string str)
            return Equals(str, StringComparison.OrdinalIgnoreCase);
        return base.Equals(obj);
    }

    public override int GetHashCode()
    {
        return _rawName.GetHashCode();
    }

    public static implicit operator string(DynamicModuleName d) => d._rawName;
}
