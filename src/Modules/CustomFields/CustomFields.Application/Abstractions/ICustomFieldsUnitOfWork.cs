using Core.Domain.Abstractions;

namespace CustomFields.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that CustomFields module handlers strictly commit transactions to the CustomFieldsDbContext.
      /// </summary>
public interface ICustomFieldsUnitOfWork : IUnitOfWork
{
}