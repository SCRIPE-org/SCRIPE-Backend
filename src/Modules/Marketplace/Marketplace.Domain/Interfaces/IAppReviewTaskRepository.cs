using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppReviewTask"/> persistence operations.
/// Inherits standard CRUD from the base repository. No custom queries needed —
/// review tasks are always accessed via their parent <see cref="AppSubmission"/>.
/// </summary>
public interface IAppReviewTaskRepository : IRepository<AppReviewTask, Guid>
{
}
