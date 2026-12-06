# Media.Application

## Overview
AstraFlow CQRS commands and queries for chunked upload sessions, download session issuance, media asset CRUD, storage metering, and entity-type registry integration (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddMediaApplication` — registers `IEntityTypeCatalog` (`MediaEntityTypeCatalog`) and `IEntityExistenceChecker` (`MediaEntityExistenceChecker`)
- **Abstractions (`./Abstractions/`)**: `IMediaUnitOfWork`, `IMediaStorageUsageReader`, `MediaFilePathNormalizer`
- **Commands (`./Commands/`)**: `StartUploadSessionCommand` (`StartUploadSessionCommandHandler.OwnerResolver.cs`, `StartUploadSessionCommandValidator`), `UploadChunkCommand` (`UploadChunkCommandValidator`), `MediasCommands.cs` (`CreateMediasCommandHandler`, `UpdateMediasCommandHandler`, `DeleteMediasCommandHandler` + validators)
- **Queries (`./Queries/`)**: `DownloadQueries.cs` (`CreateDownloadSessionCommandValidator`), `MediasQueries.cs` (`GetMediasQueryHandler`, `GetMediasByIdQueryHandler`)
- **DTOs, Mapping & Services (`./DTOs/`, `./Mapping/`, `./Services/`)**: `MediaFileResponse`, `MediasResponse`, `MediasListResponse`, `CreateMediasRequest`, `UpdateMediasRequest`, `MediasMaps.cs`, `MediaEntityExistenceChecker`

## Invariants
- **Owner-Bound Upload Sessions**: `StartUploadSessionCommandHandler.OwnerResolver` resolves and binds the owning entity and tenant before accepting chunks in `UploadChunkCommand`; file paths are canonicalized via `MediaFilePathNormalizer`.
- **Authenticated Download Minting**: Private media files are never exposed via unauthenticated raw storage paths; access is minted through `DownloadQueries.cs` after validating tenant/grant ownership.
- **Zero Peer Dependencies**: `Media.Application.csproj` references only `Media.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Coordinates upload session staging, chunk persistence, and metadata updates through `IMediaUnitOfWork` and reads quota utilization through `IMediaStorageUsageReader`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Media.Application.Tests/Media.Application.Tests.csproj`
