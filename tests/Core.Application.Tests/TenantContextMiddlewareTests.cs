using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Core.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for <see cref="TenantContextMiddleware"/>
/// (SCRIPE recovery finding F-13). The middleware calls the THROWING
/// <see cref="IIdEncryptionService.Decrypt"/> directly on the client-supplied
/// <c>X-Tenant-Context</c> header. A malformed/tampered/stale value throws
/// <c>CryptographicException</c>/<c>FormatException</c> before the middleware's
/// own 403 branch (`targetTenantId == Guid.Empty`) can ever run -- that branch is
/// dead for exactly the same reason as the CustomFields root cause: the real
/// service never returns <c>Guid.Empty</c> for bad input, it throws.
///
/// Uses the REAL <see cref="IdEncryptionService"/> so the exception is genuinely
/// thrown, not merely asserted against a mocked return value.
///
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md
/// case E (authorization/tenant-context identifiers) -- must fail closed with a
/// typed 403, never an uncontrolled 500, and a decode failure must never widen
/// scope.
/// </summary>
public sealed class TenantContextMiddlewareTests
{
    private const string HeaderName = "X-Tenant-Context";
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Microsoft.Extensions.Options.Options.Create(new IdEncryptionOptions())
    );

    private static ICurrentUser DrillDownCapableUser(Guid callerTenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.HasPermission("tenants.drill_down").Returns(true);
        user.ClaimTenantId.Returns(callerTenantId);
        user.IsSystemProtectedAdmin.Returns(false);
        user.Id.Returns(Guid.NewGuid());
        return user;
    }

    public static TheoryData<string> BadHeaderValues() =>
        new()
        {
            "not-a-valid-encrypted-payload!!", // malformed base64
            "undefined",
            "",
            "AAAA", // valid base64, invalid protected payload
        };

    [Theory]
    [MemberData(nameof(BadHeaderValues))]
    public async Task InvokeAsync_MalformedTenantContextHeader_Returns403_NotThrow(string badHeader)
    {
        if (string.IsNullOrEmpty(badHeader))
        {
            return; // empty header short-circuits before any decode (existing, correct behavior)
        }

        var currentUser = DrillDownCapableUser(Guid.NewGuid());
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = badHeader;
        context.Response.Body = new MemoryStream();

        var act = async () =>
            await middleware.InvokeAsync(
                context,
                currentUser,
                _realIdEncryption,
                tenantHierarchy,
                Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
            );
        await act.Should()
            .NotThrowAsync(
                "a malformed tenant-context header must be rejected with a typed 403, not an uncontrolled 500"
            );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task InvokeAsync_IdEncryptedUnderRotatedKey_Returns403_NotThrow()
    {
        var rotatedKeyEncryption = new IdEncryptionService(
            Microsoft.Extensions.Options.Options.Create(
                new IdEncryptionOptions { Key = "a-completely-different-recovery-test-key-0001" }
            )
        );
        var staleHeader = rotatedKeyEncryption.Encrypt(Guid.NewGuid());

        var currentUser = DrillDownCapableUser(Guid.NewGuid());
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = staleHeader;
        context.Response.Body = new MemoryStream();

        var act = async () =>
            await middleware.InvokeAsync(
                context,
                currentUser,
                _realIdEncryption,
                tenantHierarchy,
                Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
            );
        await act.Should().NotThrowAsync();

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task InvokeAsync_ValidDescendantTenant_CallsNext()
    {
        var callerTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var validHeader = _realIdEncryption.Encrypt(targetTenantId);

        var currentUser = DrillDownCapableUser(callerTenantId);
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        tenantHierarchy
            .IsDescendantOrSameAsync(callerTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = validHeader;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _realIdEncryption,
            tenantHierarchy,
            Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
        );

        await next.Received(1).Invoke(context);
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId].Should().Be(targetTenantId);
    }

    [Fact]
    public async Task InvokeAsync_ValidNonDescendantTenant_Returns403_NotNext()
    {
        var callerTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var validHeader = _realIdEncryption.Encrypt(targetTenantId);

        var currentUser = DrillDownCapableUser(callerTenantId);
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        tenantHierarchy
            .IsDescendantOrSameAsync(callerTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(false);
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = validHeader;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _realIdEncryption,
            tenantHierarchy,
            Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task InvokeAsync_TenantlessNonProtectedUser_Returns403_NotNext()
    {
        var targetTenantId = Guid.NewGuid();
        var validHeader = _realIdEncryption.Encrypt(targetTenantId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.drill_down").Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null); // Tenantless
        currentUser.IsSystemProtectedAdmin.Returns(false); // Non-protected
        currentUser.Id.Returns(Guid.NewGuid());

        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = validHeader;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _realIdEncryption,
            tenantHierarchy,
            Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task InvokeAsync_TenantlessProtectedAdminWithoutActiveTargetGrant_Returns403()
    {
        var targetTenantId = Guid.NewGuid();
        var validHeader = _realIdEncryption.Encrypt(targetTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.drill_down").Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = validHeader;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _realIdEncryption,
            tenantHierarchy,
            Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
        await tenantHierarchy
            .DidNotReceive()
            .IsDescendantOrSameAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_TenantlessProtectedAdminWithActiveTargetGrant_SetsValidatedTenantAndCallsNext()
    {
        var targetTenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var validHeader = _realIdEncryption.Encrypt(targetTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.drill_down").Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.Id.Returns(adminId);
        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var grantVerifier =
            Substitute.For<Identity.Application.Abstractions.ITenantContextGrantVerifier>();
        grantVerifier
            .HasActiveGrantAsync(adminId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        var next = Substitute.For<Func<HttpContext, Task>>();
        RequestDelegate nextDelegate = ctx => next(ctx);
        var middleware = new TenantContextMiddleware(
            nextDelegate,
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = validHeader;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(
            context,
            currentUser,
            _realIdEncryption,
            tenantHierarchy,
            grantVerifier
        );

        await next.Received(1).Invoke(context);
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId].Should().Be(targetTenantId);
        await tenantHierarchy
            .DidNotReceive()
            .IsDescendantOrSameAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }
}
