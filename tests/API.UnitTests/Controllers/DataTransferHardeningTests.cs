using System.Reflection;
using System.Text;
using System.Text.Json;
using API.Controllers.DataTransfer;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Services;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Wave 2 API &amp; Core unit tests covering DataTransferController authorization/rate-limiting/stream buffering,
/// GlobalExceptionMiddleware camelCase JSON contracts, and CurrentUserService ambient background snapshot precedence.
/// </summary>
public sealed class DataTransferHardeningTests
{
    [Fact]
    public void DataTransferController_ShouldEnforceOperationalUserOnly_AndExportHeavyRateLimitingOnHeavyEndpoints()
    {
        var controllerType = typeof(DataTransferController);
        controllerType.GetCustomAttribute<OperationalUserOnlyAttribute>().Should().NotBeNull();

        string[] heavyMethods =
        [
            nameof(DataTransferController.DownloadTemplate),
            nameof(DataTransferController.InspectUpload),
            nameof(DataTransferController.DryRun),
            nameof(DataTransferController.ExecuteImport),
            nameof(DataTransferController.ExecuteExport),
            nameof(DataTransferController.EnqueueExport),
            nameof(DataTransferController.DownloadArtifact),
        ];

        foreach (var methodName in heavyMethods)
        {
            var method = controllerType.GetMethod(methodName);
            method.Should().NotBeNull($"expected {methodName} on DataTransferController");
            var rateLimit = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
            rateLimit.Should().NotBeNull($"{methodName} must enforce rate limiting");
            rateLimit!.PolicyName.Should().Be("export-heavy");
        }
    }

    [Fact]
    public async Task DataTransferController_InspectUpload_WhenFormFileStreamIsNonSeekable_BuffersIntoSeekableStream()
    {
        var mediator = Substitute.For<ISender>();
        InspectDataExchangeUploadCommand? capturedCommand = null;
        var capturedCanSeekDuringDispatch = false;
        byte[]? capturedBytes = null;

        mediator
            .Send(Arg.Any<InspectDataExchangeUploadCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var cmd = ci.Arg<InspectDataExchangeUploadCommand>();
                capturedCommand = cmd;
                capturedCanSeekDuringDispatch = cmd.FileStream.CanSeek;
                using var copy = new MemoryStream();
                cmd.FileStream.CopyTo(copy);
                capturedBytes = copy.ToArray();

                return Result.Success(
                    new DataExchangeInspectResponseDto(
                        Guid.NewGuid(),
                        cmd.FileName,
                        "csv",
                        capturedBytes.Length,
                        cmd.EntityKey,
                        cmd.MultiSheet,
                        []
                    )
                );
            });

        var controller = new DataTransferController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var rawBytes = "Email,FullName\nplayer@zamalek.sc,Shikabala\n"u8.ToArray();
        await using var nonSeekable = new NonSeekableReadStream(rawBytes);
        var formFile = Substitute.For<IFormFile>();
        formFile.Length.Returns(rawBytes.Length);
        formFile.FileName.Returns("players.csv");
        formFile.OpenReadStream().Returns(nonSeekable);

        var result = await controller.InspectUpload("crm.lead", multiSheet: false, file: formFile);

        result.Should().BeOfType<OkObjectResult>();
        capturedCommand.Should().NotBeNull();
        capturedCanSeekDuringDispatch.Should().BeTrue();
        capturedCommand!
            .FileStream.CanSeek.Should()
            .BeFalse("controller must dispose temporary MemoryStream buffer in finally");
        capturedBytes.Should().Equal(rawBytes);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_SerializesUnhandledErrorsAsCamelCaseJson()
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Sensitive internal stack detail"),
            Substitute.For<ILogger<GlobalExceptionMiddleware>>(),
            env
        );

        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(body);
        var root = doc.RootElement;

        root.TryGetProperty("statusCode", out var statusProp).Should().BeTrue();
        statusProp.GetInt32().Should().Be(500);
        root.TryGetProperty("errorCode", out _).Should().BeTrue();
        root.TryGetProperty("message", out var msgProp).Should().BeTrue();
        msgProp.GetString().Should().Be("An internal error occurred.");

        // Ensure PascalCase keys are NOT emitted
        root.TryGetProperty("StatusCode", out _).Should().BeFalse();
        root.TryGetProperty("ErrorCode", out _).Should().BeFalse();
    }

    [Fact]
    public void CurrentUserService_WhenHttpContextAbsentAndAmbientActive_HonorsAmbientContextWithoutLeakingCache()
    {
        var actorId = Guid.NewGuid();
        var homeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var memberTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns((HttpContext?)null);

        var permissionCache = Substitute.For<IUserPermissionCache>();
        var leakedHomePerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "home.secret.permission",
            "custom-fields.view-sensitive",
        };
        permissionCache
            .TryGetCachedPermissions(actorId, out Arg.Any<HashSet<string>>()!)
            .Returns(ci =>
            {
                ci[1] = leakedHomePerms;
                return true;
            });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            permissionCache,
            Substitute.For<ITenantHierarchyService>()
        );

        var snapshot1 = new DataTransferActorSnapshot(
            UserId: actorId,
            Username: "scoped-worker",
            IsOperationalUser: true,
            IsSuperUser: false,
            IsSystemProtectedUser: false,
            ClaimTenantId: homeTenantId,
            ContextTenantId: memberTenantId,
            TenantHierarchyPath: $"/{homeTenantId}/",
            IncludeChildTenants: true,
            IpAddress: "127.0.0.1",
            UserAgent: "BackgroundWorker",
            Roles: ["MEMBER_USER"],
            Permissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase), // Empty home permissions
            IsMembershipContext: true,
            RestrictedFields: new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Lead"] = ["EstimatedValue", "Salary"],
            },
            PermissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.leads.view"] = "Own",
            },
            CanViewSensitiveCustomFields: false,
            EffectivePermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "datatransfer.jobs.manage",
                "crm.leads.view",
            }
        );

        using (DataExchangeAmbientContext.Begin(snapshot1))
        {
            currentUser.IsMembershipContext.Should().BeTrue();
            currentUser
                .IncludeChildTenants.Should()
                .BeFalse("membership context suppresses descendant hierarchy scope");
            currentUser.ContextTenantId.Should().Be(memberTenantId);
            ((ICurrentUser)currentUser).EffectiveTenantId.Should().Be(memberTenantId);
            currentUser.HasPermission("datatransfer.jobs.manage").Should().BeTrue();
            currentUser.HasPermission("crm.leads.view").Should().BeTrue();
            currentUser
                .HasPermission("home.secret.permission")
                .Should()
                .BeFalse("must not leak home _permissionCache");
            currentUser.HasPermission("custom-fields.view-sensitive").Should().BeFalse();
            currentUser.RestrictedFields.Should().ContainKey("Lead");
            currentUser.RestrictedFields["Lead"].Should().Contain("Salary");
            currentUser.PermissionScopes["crm.leads.view"].Should().Be("Own");

            // Nested/rotated snapshot with zero permissions must refresh cached state immediately
            var emptySnapshot = snapshot1 with
            {
                EffectivePermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                RestrictedFields = new Dictionary<string, List<string>>(
                    StringComparer.OrdinalIgnoreCase
                ),
            };

            using (DataExchangeAmbientContext.Begin(emptySnapshot))
            {
                currentUser.HasPermission("datatransfer.jobs.manage").Should().BeFalse();
                currentUser.RestrictedFields.Should().BeEmpty();
            }

            currentUser.HasPermission("datatransfer.jobs.manage").Should().BeTrue();
        }
    }

    private sealed class NonSeekableReadStream(byte[] data) : Stream
    {
        private readonly MemoryStream _inner = new(data, writable: false);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) =>
            _inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => _inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
