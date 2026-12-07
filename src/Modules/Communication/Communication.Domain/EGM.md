# Communication.Domain

## Overview
Domain entities, delivery/template enums, events, and repository contracts for SCRIPE Communication (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `ChannelConfiguration`, `DeliveryAttempt`, `MessageTemplateVersion`, `SentSmsLog` (note: `MessageTemplate` and `SentEmailLog` reside in `Core.Domain.Entities` and are mapped by `CommunicationDbContext`)
- **Enums (`./Enums/`)**: `DeliveryStatus`, `TemplateCategory`, `TemplateStatus`
- **Events (`./Events/`)**: `CommunicationEvents.cs`
- **Interfaces (`./Interfaces/`)**: `IChannelConfigurationRepository`, `ICommunicationEmailRetryRepository`, `IDeliveryAttemptRepository`, `IMessageTemplateVersionRepository`, `ISentSmsLogRepository`

## Invariants
- **Tenant Scope Boundary**: `ChannelConfiguration` and `SentSmsLog` carry non-nullable `Guid TenantId` (`StrictTenant`); `DeliveryAttempt` (child of `SentEmailLog`) and `MessageTemplateVersion` (child of `MessageTemplate`) derive scope via parent foreign keys (`SentEmailLogId`, `TemplateId`, `ChildParentScoped`).
- **Zero Peer Dependencies**: `Communication.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, events, and repository interfaces persisted by `CommunicationDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Communication.Application.Tests/Communication.Application.Tests.csproj`
