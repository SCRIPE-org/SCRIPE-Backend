using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Core.Application.Tests;

/// <summary>
/// Coverage for <see cref="EncryptedGuidModelBinder"/> (SCRIPE recovery findings
/// F-14, F-15). The binder already wraps its decode in try/catch, so a malformed
/// value never crashes -- but two narrower defects remain, per
/// reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md:
///
///  - F-15 (fixed here): on a NULLABLE parameter, a failed decode bound `null`
///    and reported binding SUCCESS. A single-value filter therefore silently
///    became "no filter" on any malformed id -- a scope-widening bug, not a
///    crash. The fix reports a model error instead, so ASP.NET's automatic
///    400 response fires.
///  - F-14 (recorded, NOT fixed here): a plain, unencrypted Guid is accepted
///    as valid input (`Guid.TryParse` runs before any decrypt). This bypasses
///    the opacity guarantee the whole IIdEncryptionService layer exists for.
///    Removing it is a public-contract change (any caller currently sending a
///    raw Guid on one of the 14 parameters using this binder would break) and
///    needs a product decision, not a silent fix -- left exactly as coded,
///    and asserted as CURRENT (not endorsed) behavior below so a future
///    change to it is a deliberate, visible diff.
/// </summary>
public sealed class EncryptedGuidModelBinderTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Microsoft.Extensions.Options.Options.Create(new IdEncryptionOptions())
    );

    private static DefaultModelBindingContext BindingContextFor(
        string modelName,
        string value,
        bool nullable
    )
    {
        var httpContext = new DefaultHttpContext();
        var actionContext = new Microsoft.AspNetCore.Mvc.ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor()
        );

        var provider = new EmptyModelMetadataProvider();
        var modelType = nullable ? typeof(Guid?) : typeof(Guid);
        var metadata = provider.GetMetadataForType(modelType);

        var valueProvider = new SingleValueProvider(modelName, value);

        var bindingContext = DefaultModelBindingContext.CreateBindingContext(
            actionContext,
            valueProvider,
            metadata,
            bindingInfo: null,
            modelName: modelName
        );

        return (DefaultModelBindingContext)bindingContext;
    }

    private sealed class SingleValueProvider : IValueProvider
    {
        private readonly string _key;
        private readonly string _value;

        public SingleValueProvider(string key, string value)
        {
            _key = key;
            _value = value;
        }

        public bool ContainsPrefix(string prefix) => prefix == _key;

        public ValueProviderResult GetValue(string key) =>
            key == _key ? new ValueProviderResult(_value) : ValueProviderResult.None;
    }

    // NOTE ON ASSERTION STYLE: this is a direct unit test of the binder, outside
    // the full MVC pipeline, so ModelState never runs through ObjectModelValidator
    // -- a bound value stays "Unvalidated" rather than "Valid" even on success,
    // which makes `ModelState.IsValid` unusable here (it is false for every case,
    // success or failure, because nothing ever marks a field explicitly Valid).
    // The thing that actually matters -- whether THIS binder reported an error --
    // is `ModelState.ErrorCount`, so that is what these tests assert on.

    [Fact]
    public async Task BindModelAsync_MalformedValue_NullableParameter_ReportsModelError_NotSilentNull()
    {
        var binder = new EncryptedGuidModelBinder(_realIdEncryption);
        var context = BindingContextFor(
            "tenantId",
            "not-a-valid-encrypted-payload!!",
            nullable: true
        );

        await binder.BindModelAsync(context);

        context
            .ModelState.ErrorCount.Should()
            .BeGreaterThan(
                0,
                "a malformed encrypted id on a nullable filter parameter must be a validation error, "
                    + "not silently bound to null (which would mean \"no filter applied\" -- a scope-widening bug)"
            );
    }

    [Fact]
    public async Task BindModelAsync_MalformedValue_RequiredParameter_ReportsModelError()
    {
        var binder = new EncryptedGuidModelBinder(_realIdEncryption);
        var context = BindingContextFor("id", "not-a-valid-encrypted-payload!!", nullable: false);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BindModelAsync_ValidEncryptedId_BindsDecryptedGuid()
    {
        var targetId = Guid.NewGuid();
        var encrypted = _realIdEncryption.Encrypt(targetId);

        var binder = new EncryptedGuidModelBinder(_realIdEncryption);
        var context = BindingContextFor("id", encrypted, nullable: false);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().Be(0);
        context.Result.Model.Should().Be(targetId);
    }

    [Fact]
    public async Task BindModelAsync_PlainUnencryptedGuid_RejectedByDefault_AndAcceptedWhenFallbackEnabled()
    {
        var plainGuid = Guid.NewGuid();

        // Fail-closed default: raw unencrypted GUID is rejected
        var defaultBinder = new EncryptedGuidModelBinder(_realIdEncryption);
        var defaultCtx = BindingContextFor("id", plainGuid.ToString(), nullable: false);
        await defaultBinder.BindModelAsync(defaultCtx);
        defaultCtx.ModelState.ErrorCount.Should().BeGreaterThan(0);

        // Explicit opt-in: IdEncryption:AllowPlaintextGuidRouteFallback=true allows legacy plaintext GUID
        var optInOptions = Microsoft.Extensions.Options.Options.Create(
            new IdEncryptionOptions { AllowPlaintextGuidRouteFallback = true }
        );
        var optInBinder = new EncryptedGuidModelBinder(_realIdEncryption, optInOptions);
        var optInCtx = BindingContextFor("id", plainGuid.ToString(), nullable: false);
        await optInBinder.BindModelAsync(optInCtx);
        optInCtx.ModelState.ErrorCount.Should().Be(0);
        optInCtx.Result.Model.Should().Be(plainGuid);
    }

    [Fact]
    public async Task BindModelAsync_EmptyValue_NullableParameter_BindsNull()
    {
        var binder = new EncryptedGuidModelBinder(_realIdEncryption);
        var context = BindingContextFor("tenantId", "", nullable: true);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().Be(0);
        context.Result.Model.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BindModelAsync_EmptyOrWhitespaceValue_RequiredParameter_ReportsModelError(
        string raw
    )
    {
        var mockIds = NSubstitute.Substitute.For<IIdEncryptionService>();
        var binder = new EncryptedGuidModelBinder(mockIds);
        var context = BindingContextFor("id", raw, nullable: false);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().BeGreaterThan(0);
        context.Result.IsModelSet.Should().BeFalse();
        NSubstitute
            .SubstituteExtensions.DidNotReceive(mockIds)
            .TryDecrypt(NSubstitute.Arg.Any<string?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BindModelAsync_OversizedValue_ReportsModelError_WithoutCallingDecrypt(
        bool nullable
    )
    {
        var mockIds = NSubstitute.Substitute.For<IIdEncryptionService>();
        var oversized = new string('A', EncryptedGuidModelBinder.MaxEncryptedReferenceLength + 1);
        var binder = new EncryptedGuidModelBinder(mockIds);
        var context = BindingContextFor("id", oversized, nullable);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().BeGreaterThan(0);
        NSubstitute
            .SubstituteExtensions.DidNotReceive(mockIds)
            .TryDecrypt(NSubstitute.Arg.Any<string?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BindModelAsync_OversizedWhitespace_ReportsModelError_WithoutBindingNull(
        bool nullable
    )
    {
        var mockIds = NSubstitute.Substitute.For<IIdEncryptionService>();
        var oversizedWhitespace = new string(
            ' ',
            EncryptedGuidModelBinder.MaxEncryptedReferenceLength + 1
        );
        var binder = new EncryptedGuidModelBinder(mockIds);
        var context = BindingContextFor("id", oversizedWhitespace, nullable);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().BeGreaterThan(0);
        context.Result.IsModelSet.Should().BeFalse();
        NSubstitute
            .SubstituteExtensions.DidNotReceive(mockIds)
            .TryDecrypt(NSubstitute.Arg.Any<string?>());
    }

    [Fact]
    public async Task BindModelAsync_PlainGuid_Default_ShortCircuitsBeforeTryDecrypt()
    {
        var mockIds = NSubstitute.Substitute.For<IIdEncryptionService>();
        var binder = new EncryptedGuidModelBinder(mockIds);
        var context = BindingContextFor("id", Guid.NewGuid().ToString(), nullable: false);

        await binder.BindModelAsync(context);

        context.ModelState.ErrorCount.Should().BeGreaterThan(0);
        NSubstitute
            .SubstituteExtensions.DidNotReceive(mockIds)
            .TryDecrypt(NSubstitute.Arg.Any<string?>());
    }
}
