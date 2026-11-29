// This file is used by Code Analysis to maintain SuppressMessage
// attributes that are applied to this project.
//
// CA1848 — Use LoggerMessage delegates: Deferred to logging performance sprint.
// CA1873 — Expensive logger args: Related to CA1848, same sprint.
// CA1716 — Type 'Error' conflicts with reserved keyword:
//   Error is the core domain value object for the Result<T> pattern.
//   Every handler in every module uses it. Renaming is a breaking change.
// CA1000 — Static members on generic types:
//   Result<T>.Success/Fail/Ok are factory methods — intentional BCL-style API design.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Performance",
    "CA1848:Use the LoggerMessage delegates",
    Justification = "Logging performance refactoring is deferred to a dedicated sprint."
)]
[assembly: SuppressMessage(
    "Performance",
    "CA1873:Avoid potentially expensive string concatenation with LoggerExtensions",
    Justification = "Related to CA1848, same sprint."
)]
[assembly: SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Target = "~T:Core.Domain.Result`1",
    Justification = "Error is a domain value object; the CA1716 hit is on the generic static member, not the class itself."
)]
[assembly: SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Target = "~T:Core.Domain.Result`1",
    Justification = "Result<T>.Success/Fail are factory methods — same pattern as Task<T>.FromResult<T>() in BCL."
)]
