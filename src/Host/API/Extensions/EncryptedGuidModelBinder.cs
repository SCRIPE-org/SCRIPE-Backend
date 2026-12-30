using System;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace API.Extensions;

/// <summary>
/// Model binder that automatically intercepts encrypted Guid strings from route or query parameters
/// and decrypts them using the <see cref="IIdEncryptionService"/> before they reach action method parameters.
/// Supports both <see cref="Guid"/> and <see cref="Guid"/>? parameter types.
/// Raw unencrypted GUIDs are rejected fail-closed by default unless
/// <see cref="IdEncryptionOptions.AllowPlaintextGuidRouteFallback"/> is explicitly enabled.
/// </summary>
public sealed class EncryptedGuidModelBinder : IModelBinder
{
    /// <summary>
    /// Maximum accepted transport length for encrypted Guid references before decryption is attempted.
    /// </summary>
    public const int MaxEncryptedReferenceLength = 128;

    private readonly IIdEncryptionService _idEncryption;
    private readonly IOptions<IdEncryptionOptions>? _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="EncryptedGuidModelBinder"/> class.
    /// </summary>
    public EncryptedGuidModelBinder(
        IIdEncryptionService idEncryption,
        IOptions<IdEncryptionOptions>? options = null
    )
    {
        _idEncryption = idEncryption;
        _options = options;
    }

    /// <inheritdoc />
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        if (bindingContext == null)
        {
            throw new ArgumentNullException(nameof(bindingContext));
        }

        var modelName = bindingContext.ModelName;
        var valueProviderResult = bindingContext.ValueProvider.GetValue(modelName);

        if (valueProviderResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(modelName, valueProviderResult);

        var value = valueProviderResult.FirstValue;
        var isNullable = Nullable.GetUnderlyingType(bindingContext.ModelType) != null;

        if (value is not null && value.Length > MaxEncryptedReferenceLength)
        {
            bindingContext.ModelState.TryAddModelError(modelName, "Invalid encrypted Guid ID.");
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            if (isNullable)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }
            else
            {
                bindingContext.ModelState.TryAddModelError(modelName, "Invalid encrypted Guid ID.");
            }
            return Task.CompletedTask;
        }

        var effectiveOptions =
            _options?.Value
            ?? bindingContext
                .HttpContext.RequestServices?.GetService<IOptions<IdEncryptionOptions>>()
                ?.Value;
        var allowPlaintextFallback = effectiveOptions?.AllowPlaintextGuidRouteFallback ?? false;

        if (Guid.TryParse(value, out var plainGuid))
        {
            if (!allowPlaintextFallback || plainGuid == Guid.Empty)
            {
                bindingContext.ModelState.TryAddModelError(modelName, "Invalid encrypted Guid ID.");
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(plainGuid);
            return Task.CompletedTask;
        }

        // If not an allowed plain Guid, try decrypting it. Uses the non-throwing overload:
        // a failed decode is a client-supplied-value problem, not a control-flow
        // exception, and (recovery finding F-15) must always be reported as a
        // model error -- even on a nullable parameter, where silently binding
        // `null` would turn a malformed filter value into "no filter applied",
        // silently widening the query's scope.
        var decryptedGuid = _idEncryption.TryDecrypt(value);
        if (decryptedGuid is not null && decryptedGuid != Guid.Empty)
        {
            bindingContext.Result = ModelBindingResult.Success(decryptedGuid.Value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(modelName, "Invalid encrypted Guid ID.");
        }

        return Task.CompletedTask;
    }
}
