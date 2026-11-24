using System;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace API.Extensions;

/// <summary>
/// Model binder that automatically intercepts encrypted Guid strings from route or query parameters
/// and decrypts them using the IIdEncryptionService before they reach action method parameters.
/// Supports both Guid and Guid? parameter types.
/// </summary>
public sealed class EncryptedGuidModelBinder : IModelBinder
{
    private readonly IIdEncryptionService _idEncryption;

    public EncryptedGuidModelBinder(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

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

        if (string.IsNullOrWhiteSpace(value))
        {
            if (isNullable)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }
            else
            {
                bindingContext.Result = ModelBindingResult.Success(Guid.Empty);
            }
            return Task.CompletedTask;
        }

        // Try parsing as normal Guid first (fallback in case it is already unencrypted)
        if (Guid.TryParse(value, out var plainGuid))
        {
            if (plainGuid == Guid.Empty)
            {
                bindingContext.ModelState.TryAddModelError(modelName, "Invalid encrypted Guid ID.");
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(plainGuid);
            return Task.CompletedTask;
        }

        // If not a plain Guid, try decrypting it. Uses the non-throwing overload:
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
