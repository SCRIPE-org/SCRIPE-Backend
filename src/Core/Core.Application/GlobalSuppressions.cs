// This file is used by Code Analysis to maintain SuppressMessage
// attributes that are applied to this project.
// Project-level suppressions either have no target or are given
// a specific target and scoped to a namespace, type, member, or attribute.
//
// CA1848 — Use LoggerMessage delegates instead of LoggerExtensions:
//   Converting ~400+ logging calls to [LoggerMessage] delegates is a separate
//   performance refactoring sprint. The current logger calls are correct and readable.
//   See: https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1848
//
// CA1873 — Expensive logger argument evaluation:
//   Related to CA1848 — applies to string interpolation in logger calls.
//   Will be resolved in the same sprint as CA1848 by switching to [LoggerMessage].
//
// CA1711 — Type names ending in 'Permission', 'Queue', 'EventHandler':
//   These are domain entity names that reflect the ubiquitous language of the system.
//   Permission, RolePermission, TenantPermission are EF entity tables; renaming them
//   would require a database migration and break existing data.
//   IEmailQueue and IDomainEventHandler are established interface contracts.
//
// CA1716 — Type name 'Error' conflicts with reserved keyword:
//   Error is a core domain value object representing operation failures.
//   It is the foundation of the Result<T> pattern used across all modules.
//   Renaming would cascade to every handler in every module.
//
// CA1000 — Static members on generic types (Result<T>):
//   Result<T>.Success(value) and Result<T>.Fail(message) are intentional factory methods
//   on a generic type — the same pattern used by Task<T>.FromResult<T>() in the BCL.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Performance",
    "CA1848:Use the LoggerMessage delegates",
    Justification = "Logging performance refactoring is deferred — see sprint backlog."
)]
[assembly: SuppressMessage(
    "Performance",
    "CA1873:Avoid potentially expensive string concatenation with LoggerExtensions",
    Justification = "Related to CA1848 — will be fixed in the same logging performance sprint."
)]
