namespace Core.Infrastructure.Architecture;

/// <summary>
/// Represents the IModuleSeeder type.
/// </summary>
public interface IModuleSeeder
{
    string ModuleName { get; }
    int Order { get; }
    Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
    Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
}
