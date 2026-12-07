# Communication.Application

## Overview
AstraFlow CQRS template lifecycle handlers, email media upload commands/validators, unit-of-work contract, and entity-type registry hooks for Communication (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddCommunicationApplication` (registers `IEntityTypeCatalog` -> `CommunicationEntityTypeCatalog`, `IEntityExistenceChecker` -> `CommunicationEntityExistenceChecker`), `GetAssembly()`
- **Abstractions (`./Abstractions/`)**: `ICommunicationUnitOfWork`
- **Commands (`./Commands/`)**: `UploadEmailAttachmentCommand` (+ validator), `UploadEmailImageCommand` (+ validator), `Templates/PublishMessageTemplateCommandHandler`, `Templates/ArchiveMessageTemplateCommandHandler`
- **Services & Catalogs**: `CommunicationEntityTypeCatalog`, `CommunicationEntityExistenceChecker`

## Invariants
- **Cross-Module Entity Discovery**: Exposes Communication entity types and existence checks solely through Core `IEntityTypeCatalog` and `IEntityExistenceChecker`.
- **Feature Gating**: Operations respect `Communication.Enabled`, `Communication.EmailTemplates.Enabled`, `Communication.ManualEmails.Enabled`, `Communication.BulkEmails.Enabled`, and `Communication.Notifications.Enabled`.
- **Zero Peer Dependencies**: References only `Communication.Domain` and `Core.Application`.

## Side Effects
- Persists template status transitions via `ICommunicationUnitOfWork` and delegates email attachment/image storage through Core media abstractions.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Communication.Application.Tests/Communication.Application.Tests.csproj`
