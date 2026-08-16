using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldOption repository interface (Wave 1 Step 1.2, design spec §8).
/// No extra members beyond the generic base — FieldOption.Key is positional
/// per FieldVersion (design spec analysis doc, ruling D8), so a brand-new
/// FieldVersion (see FieldVersionRepository's doc comment) always starts with
/// zero options; no separate existence check is needed here.
/// </summary>
public interface IFieldOptionRepository : IRepository<FieldOption, Guid>
{
}
