using Core.Infrastructure.Persistence;
using CustomFields.Application.Abstractions;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
      /// CustomFields-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap CustomFieldsDbContext.
      /// </summary>
public sealed class CustomFieldsUnitOfWork : UnitOfWork, ICustomFieldsUnitOfWork
{
public CustomFieldsUnitOfWork(CustomFieldsDbContext context) : base(context)
{
}
}