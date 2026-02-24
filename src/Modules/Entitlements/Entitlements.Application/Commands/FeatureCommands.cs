using Core.Application.Messaging;
using Core.Application.Caching;

namespace Entitlements.Application.Commands;

/// <summary>
      /// Create a new feature
      /// </summary>
public sealed record CreateFeatureCommand(
string Name,
string? Description
) : ICommand<string>, IInvalidatesCache
      {
      public string[] CachePrefixesToInvalidate => ["Features:"];
      }

            /// <summary>
                  /// Update an existing feature
                  /// </summary>
            public sealed record UpdateFeatureCommand(
            string Id,
            string Name,
            string? Description,
            bool IsActive
            ) : ICommand, IInvalidatesCache
            {
            public string[] CachePrefixesToInvalidate => ["Features:"];
            }

            /// <summary>
                  /// Delete a feature (soft delete)
                  /// </summary>
            public sealed record DeleteFeatureCommand(string Id) : ICommand, IInvalidatesCache
            {
            public string[] CachePrefixesToInvalidate => ["Features:"];
            }
