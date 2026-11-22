using System.Reflection;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using Core.Application.Abstractions;
using Core.Application.Mapping.Resolvers;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Mapping;

public class SecureIdEncryptResolverDiTests
{
    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        private readonly string _prefix;

        public FakeIdEncryptionService(string prefix) => _prefix = prefix;

        public string Encrypt(Guid id) => _prefix + id;

        public Guid Decrypt(string encryptedId) =>
            Guid.Parse(encryptedId.Substring(_prefix.Length));

        public Guid? TryDecrypt(string encryptedId)
        {
            if (
                encryptedId.StartsWith(_prefix)
                && Guid.TryParse(encryptedId.Substring(_prefix.Length), out var id)
            )
            {
                return id;
            }
            return null;
        }

        public string EncryptInt(int id) => _prefix + id;

        public int DecryptInt(string encryptedId) =>
            int.Parse(encryptedId.Substring(_prefix.Length));

        public string EncryptString(string plainText) => _prefix + plainText;

        public string DecryptString(string encryptedText) =>
            encryptedText.Substring(_prefix.Length);
    }

    [Fact]
    public void SecureIdEncryptResolver_WhenResolvedViaActivatorUtilities_ResolvesDecoratedConstructorWithoutAmbiguity()
    {
        // Arrange
        var services = new ServiceCollection();
        var fakeService = new FakeIdEncryptionService("di_test_");
        services.AddSingleton<IIdEncryptionService>(fakeService);
        var serviceProvider = services.BuildServiceProvider();

        // Act - ActivatorUtilities throws InvalidOperationException if multiple constructors exist without [ActivatorUtilitiesConstructor]
        var resolver = ActivatorUtilities.CreateInstance<SecureIdEncryptResolver>(serviceProvider);

        // Assert
        Assert.NotNull(resolver);
        var testId = Guid.NewGuid();
        var resolved = resolver.Resolve(testId);
        Assert.Equal($"di_test_{testId}", resolved);
    }

    [Fact]
    public void SecureIdEncryptResolver_HasActivatorUtilitiesConstructorAttributeOnPrimaryConstructor()
    {
        // Arrange
        var constructors = typeof(SecureIdEncryptResolver).GetConstructors();

        // Act
        var decoratedConstructors = constructors
            .Where(c =>
                c.GetCustomAttributes(typeof(ActivatorUtilitiesConstructorAttribute), false).Any()
            )
            .ToList();

        // Assert
        Assert.Single(decoratedConstructors);

        var primaryCtor = decoratedConstructors.Single();
        var parameters = primaryCtor.GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(IIdEncryptionService), parameters[0].ParameterType);
        Assert.Equal(typeof(SecureIdMapper), parameters[1].ParameterType);
        Assert.True(parameters[1].IsOptional);
    }

    [Fact]
    public void SecureIdEncryptNonNullableResolver_HasActivatorUtilitiesConstructorAttribute()
    {
        // Arrange
        var constructors = typeof(SecureIdEncryptNonNullableResolver).GetConstructors();

        // Act
        var decoratedConstructors = constructors
            .Where(c =>
                c.GetCustomAttributes(typeof(ActivatorUtilitiesConstructorAttribute), false).Any()
            )
            .ToList();

        // Assert
        Assert.Single(decoratedConstructors);
        var primaryCtor = decoratedConstructors.Single();
        var parameters = primaryCtor.GetParameters();
        Assert.Single(parameters);
        Assert.Equal(typeof(SecureIdMapper), parameters[0].ParameterType);
    }

    [Fact]
    public void SecureIdEncryptResolver_RetainsParameterlessConstructorForReflectionCompatibility()
    {
        // Activator.CreateInstance requires parameterless constructor
        var resolver = Activator.CreateInstance<SecureIdEncryptResolver>();
        Assert.NotNull(resolver);
    }
}
