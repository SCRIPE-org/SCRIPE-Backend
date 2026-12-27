using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;
using API.Controllers;
using API.Helpers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Authentication;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Domain.Entities;
using Media.Infrastructure.BackgroundJobs;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using BulkDeleteUsersCommandDto = global::Identity.Application.Commands.CustomerAccount.BulkDeleteCustomerAccountsCommand;
using BulkUpdateUsersStatusCommandDto = global::Identity.Application.Commands.CustomerAccount.BulkUpdateCustomerAccountsStatusCommand;
using UpdateRoleCommandDto = global::Identity.Application.Commands.Role.UpdateRoleCommand;
using UpdateRoleRequestDto = global::Identity.Application.DTOs.Role.UpdateRoleRequest;

namespace API.UnitTests;

/// <summary>
/// Regression tests for RBAC controllers, PAT boundary guards, SVG/magic-byte hardening,
/// UploadService identity binding/singleton DI safety, and Media chunked upload / quota / cleanup security.
/// </summary>
[Collection("MediaTempDirectory")]
public sealed class RbacAndMediaSecurityHardeningTests
{
    private static readonly byte[] ValidPngHeader =
    [
        0x89,
        0x50,
        0x4E,
        0x47,
        0x0D,
        0x0A,
        0x1A,
        0x0A,
        0x00,
        0x00,
        0x00,
        0x0D,
    ];

    [Fact]
    public async Task RolesController_UpdateRole_ForwardsRowVersionToCommand()
    {
        var sender = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        UpdateRoleCommandDto? captured = null;
        sender
            .Send(Arg.Do<UpdateRoleCommandDto>(c => captured = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = new RolesController(sender, idEncryption, currentUser);
        var expectedRowVersion = new byte[] { 1, 2, 3, 4 };
        var request = new UpdateRoleRequestDto("NameEn", "NameAr", null, null, 5)
        {
            RowVersion = expectedRowVersion,
        };

        var result = await controller.UpdateRole("enc-role-1", request);

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.RowVersion.Should().Equal(expectedRowVersion);
    }

    [Fact]
    public async Task UsersController_BulkEndpoints_RejectEmptyOrUndecryptableIdsWithBadRequest()
    {
        var sender = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        var controller = new CustomerAccountsController(sender, idEncryption);
        var invalidIds = new BulkIdsRequest { "not-valid-1", "not-valid-2" };

        var activateResult = await controller.BulkActivate(invalidIds);
        var deactivateResult = await controller.BulkDeactivate(invalidIds);
        var deleteResult = await controller.BulkDelete(new BulkIdsRequest());

        activateResult.Should().BeOfType<BadRequestObjectResult>();
        deactivateResult.Should().BeOfType<BadRequestObjectResult>();
        deleteResult.Should().BeOfType<BadRequestObjectResult>();
        await sender
            .DidNotReceive()
            .Send(Arg.Any<BulkUpdateUsersStatusCommandDto>(), Arg.Any<CancellationToken>());
        await sender
            .DidNotReceive()
            .Send(Arg.Any<BulkDeleteUsersCommandDto>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AccountController_RejectPatAuthFilterAndSendResult_BlockPatAuthentication()
    {
        var filterAttr = typeof(AccountController)
            .GetCustomAttributes(inherit: true)
            .OfType<IAsyncAuthorizationFilter>()
            .FirstOrDefault();
        filterAttr.Should().NotBeNull();

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("auth_method", "pat")], "PatTest")
        );

        var authContext = new AuthorizationFilterContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
            []
        );

        await filterAttr!.OnAuthorizationAsync(authContext);
        var filterResult = authContext.Result as ObjectResult;
        filterResult.Should().NotBeNull();
        filterResult!.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        var sender = Substitute.For<ISender>();
        var currentUser = Substitute.For<ICurrentUser>();
        var controller = new AccountController(sender, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var actionResult = await controller.GetContext(CancellationToken.None) as ObjectResult;
        actionResult.Should().NotBeNull();
        actionResult!.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await sender
            .DidNotReceiveWithAnyArgs()
            .Send(default(global::Identity.Application.Queries.Account.GetAccountContextQuery)!);
    }

    [Fact]
    public async Task UploadsController_DeclaresAuthAndSizeLimits_AndEnforcesMediaFeatureAndStorageQuota()
    {
        foreach (
            var methodName in new[]
            {
                nameof(UploadsController.UploadImage),
                nameof(UploadsController.UploadVideo),
                nameof(UploadsController.InitializeUpload),
                nameof(UploadsController.UploadChunk),
                nameof(UploadsController.GetStatus),
            }
        )
        {
            var method = typeof(UploadsController).GetMethod(methodName);
            method.Should().NotBeNull();
            method!.GetCustomAttribute<OperationalUserOnlyAttribute>().Should().NotBeNull();
            var perm = method.GetCustomAttribute<PermissionRequiredAttribute>();
            perm.Should().NotBeNull();
        }

        foreach (
            var writeMethod in new[]
            {
                nameof(UploadsController.UploadImage),
                nameof(UploadsController.UploadVideo),
                nameof(UploadsController.InitializeUpload),
                nameof(UploadsController.UploadChunk),
            }
        )
        {
            typeof(UploadsController)
                .GetMethod(writeMethod)!
                .GetCustomAttribute<RequestSizeLimitAttribute>()
                .Should()
                .NotBeNull();
        }

        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Media.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var controller = new UploadsController(
            Substitute.For<IUploadService>(),
            Substitute.For<IFileService>(),
            Substitute.For<IMediaFileRegistrar>(),
            currentUser,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityExistenceRegistry>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILocalizer>(),
            featureChecker,
            Substitute.For<IMediaStorageUsageReader>()
        );

        var bytes = ValidPngHeader;
        await using var stream = new MemoryStream(bytes);
        var formFile = new FormFile(stream, 0, bytes.Length, "file", "logo.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png",
        };

        var result = await controller.UploadImage(formFile, null, CancellationToken.None);
        var objectResult = result as ObjectResult;
        objectResult.Should().NotBeNull();
        objectResult!.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task PersonalAccessTokenAuthenticationHandler_StripsWildcardScopes()
    {
        var userId = Guid.NewGuid();
        var patId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var authenticator = Substitute.For<IPersonalAccessTokenAuthenticator>();
        authenticator
            .AuthenticateAsync("scr_pat_sample", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                new PersonalAccessTokenValidationResult(
                    IsValid: true,
                    UserId: userId,
                    PatId: patId,
                    Username: "pat-user",
                    TenantId: tenantId,
                    EffectivePermissions: ["*", "bookings.*", "bookings.view", "venues.view"]
                )
            );

        var services = new ServiceCollection().AddSingleton(authenticator).BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
        httpContext.Request.Headers.Authorization = "Bearer scr_pat_sample";

        var optionsMonitor = Substitute.For<IOptionsMonitor<AuthenticationSchemeOptions>>();
        optionsMonitor.Get(Arg.Any<string>()).Returns(new AuthenticationSchemeOptions());
        var handler = new PersonalAccessTokenAuthenticationHandler(
            optionsMonitor,
            NullLoggerFactory.Instance,
            UrlEncoder.Default
        );
        await handler.InitializeAsync(
            new AuthenticationScheme(
                "PAT",
                "PAT",
                typeof(PersonalAccessTokenAuthenticationHandler)
            ),
            httpContext
        );

        var authResult = await handler.AuthenticateAsync();

        authResult.Succeeded.Should().BeTrue();
        var patScopes = authResult.Principal!.FindAll("pat_scope").Select(c => c.Value).ToList();
        patScopes.Should().Contain("bookings.view");
        patScopes.Should().Contain("venues.view");
        patScopes.Should().NotContain("*");
        patScopes.Should().NotContain("bookings.*");
    }

    [Fact]
    public void FileService_SanitizeSvgContent_StripsSmilObfuscatedUrisAndRejectsDtd()
    {
        const string maliciousSvg = """
            <svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)">
              <script>alert(2)</script>
              <set attributeName="href" to="javascript:alert(3)" />
              <animate attributeName="onload" to="alert(4)" />
              <use href="https://evil.example/payload.svg#x" />
              <style>*{background:url(data:text/html,evil)}</style>
              <a href="java&#x0a;script:alert(5)"><rect width="10" height="10" /></a>
              <rect width="20" height="20" />
            </svg>
            """;

        var sanitized = FileService.SanitizeSvgContent(maliciousSvg);

        sanitized.Should().NotContain("script");
        sanitized.Should().NotContain("onload");
        sanitized.Should().NotContain("javascript:");
        sanitized.Should().NotContain("<set");
        sanitized.Should().NotContain("<animate");
        sanitized.Should().NotContain("<use");
        sanitized.Should().NotContain("<style");
        sanitized.Should().Contain("<rect width=\"20\" height=\"20\"");

        const string dtdSvg = """
            <!DOCTYPE svg [<!ENTITY xxe SYSTEM "file:///etc/passwd">]>
            <svg xmlns="http://www.w3.org/2000/svg"><text>&xxe;</text></svg>
            """;
        Assert.Throws<XmlException>(() => FileService.SanitizeSvgContent(dtdSvg));
    }

    [Fact]
    public async Task UploadService_EnforcesCallerBindingExtensionSchemeAndResolvesScopedFileService()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userA = Guid.NewGuid();
        var accessor = Substitute.For<IHttpContextAccessor>();

        ClaimsPrincipal BuildPrincipal(Guid tenantId, Guid userId) =>
            new(
                new ClaimsIdentity(
                    [
                        new Claim("tenantId", tenantId.ToString()),
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    ],
                    "Test"
                )
            );

        accessor.HttpContext.Returns(
            new DefaultHttpContext { User = BuildPrincipal(tenantA, userA) }
        );

        var scopedFileService = Substitute.For<IFileService>();
        scopedFileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                "avatar.png",
                "image",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("/api/files/images/saved.png");

        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(accessor)
            .AddScoped(_ => scopedFileService)
            .AddSingleton<IUploadService, UploadService>()
            .BuildServiceProvider(
                new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
            );
        services.GetRequiredService<IUploadService>().Should().NotBeNull();
        var uploadService = new UploadService(
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<UploadService>.Instance,
            accessor
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            uploadService.InitializeUploadAsync("evil.exe", 64, "image")
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            uploadService.InitializeUploadAsync("avatar.png", 64, "shell")
        );

        var uploadId = await uploadService.InitializeUploadAsync(
            "avatar.png",
            ValidPngHeader.Length,
            "image"
        );

        await using var chunkStream = new MemoryStream(ValidPngHeader);
        await uploadService.UploadChunkAsync(uploadId, chunkStream, 0);

        // Foreign tenant must neither read status nor complete upload
        accessor.HttpContext.Returns(
            new DefaultHttpContext { User = BuildPrincipal(tenantB, userA) }
        );
        var foreignStatus = await uploadService.GetUploadStatusAsync(uploadId);
        foreignStatus.Should().BeNull();
        var foreignComplete = await uploadService.CompleteUploadAsync(uploadId);
        foreignComplete.Should().BeNull();

        // Owner can complete via IServiceScopeFactory -> scoped IFileService
        accessor.HttpContext.Returns(
            new DefaultHttpContext { User = BuildPrincipal(tenantA, userA) }
        );
        var url = await uploadService.CompleteUploadAsync(uploadId);
        url.Should().Be("/api/files/images/saved.png");
    }

    [Fact]
    public async Task StartUploadSession_RejectsDisallowedExtensionAndExcessChunks()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var handler = new StartUploadSessionCommandHandler(
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IMediaStorageUsageReader>(),
            Substitute.For<IRepository<MediaFolder, Guid>>(),
            currentUser,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityExistenceRegistry>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILocalizer>()
        );

        var badExt = await handler.Handle(
            new StartUploadSessionCommand(
                tenantId,
                "payload.exe",
                "application/octet-stream",
                1024,
                1,
                null
            ),
            CancellationToken.None
        );
        badExt.IsSuccess.Should().BeFalse();

        var tooManyChunks = await handler.Handle(
            new StartUploadSessionCommand(tenantId, "photo.png", "image/png", 4096, 1001, null),
            CancellationToken.None
        );
        tooManyChunks.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UploadChunkCommandHandler_RejectsSpoofedPngMagicBytes_AndSanitizesSvgPayload()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var repo = Substitute.For<IRepository<MediaFile, Guid>>();
        MediaFile? savedEntity = null;
        repo.AddAsync(Arg.Do<MediaFile>(m => savedEntity = m), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(ci.Arg<MediaFile>()));
        var uow = Substitute.For<IMediaUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new UploadChunkCommandHandler(
            repo,
            uow,
            featureChecker,
            Substitute.For<IMediaStorageUsageReader>(),
            currentUser
        );

        var badPngSessionId = Guid.NewGuid();
        var badTempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            badPngSessionId.ToString()
        );
        var svgSessionId = Guid.NewGuid();
        var svgTempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            svgSessionId.ToString()
        );

        try
        {
            Directory.CreateDirectory(badTempDir);
            var spoofBytes = Encoding.UTF8.GetBytes("NOT_A_PNG_FILE");
            await File.WriteAllTextAsync(
                Path.Combine(badTempDir, "metadata.json"),
                JsonSerializer.Serialize(
                    new UploadSessionMetadata(
                        tenantId,
                        "fake.png",
                        "image/png",
                        spoofBytes.Length,
                        1,
                        null
                    )
                )
            );

            var badPngResult = await handler.Handle(
                new UploadChunkCommand(badPngSessionId, 0, spoofBytes),
                CancellationToken.None
            );
            badPngResult.IsSuccess.Should().BeFalse();
            await repo.DidNotReceive().AddAsync(Arg.Any<MediaFile>(), Arg.Any<CancellationToken>());

            Directory.CreateDirectory(svgTempDir);
            const string xssSvg =
                "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script><set attributeName=\"href\" to=\"javascript:1\"/><circle r=\"5\"/></svg>";
            var svgBytes = Encoding.UTF8.GetBytes(xssSvg);
            await File.WriteAllTextAsync(
                Path.Combine(svgTempDir, "metadata.json"),
                JsonSerializer.Serialize(
                    new UploadSessionMetadata(
                        tenantId,
                        "badge.svg",
                        "text/plain",
                        svgBytes.Length,
                        1,
                        null
                    )
                )
            );

            var svgResult = await handler.Handle(
                new UploadChunkCommand(svgSessionId, 0, svgBytes),
                CancellationToken.None
            );

            svgResult.IsSuccess.Should().BeTrue();
            savedEntity.Should().NotBeNull();
            savedEntity!.ContentType.Should().Be("image/svg+xml");
            savedEntity.StoragePath.Should().NotContain("\\");
            savedEntity.PublicUrl.Should().StartWith("uploads/");
            File.Exists(savedEntity.StoragePath).Should().BeTrue();
            var storedSvg = await File.ReadAllTextAsync(savedEntity.StoragePath);
            storedSvg.Should().NotContain("script");
            storedSvg.Should().NotContain("<set");
            storedSvg.Should().Contain("circle");
            TryDeleteFileSafe(savedEntity.StoragePath);
        }
        finally
        {
            TryDeleteDirectorySafe(badTempDir);
            TryDeleteDirectorySafe(svgTempDir);
        }
    }

    [Fact]
    public async Task MediaStorageUsageReader_IncludesActiveStagingChunks_AndCleanupJobPurgesExpiredOnly()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerMediaDbContext>()
            .UseInMemoryDatabase($"media-quota-{Guid.NewGuid()}")
            .Options;

        await using var db = new SqlServerMediaDbContext(options, new DatabaseOptions());
        db.MediaFiles.Add(
            new MediaFile
            {
                Id = Guid.NewGuid(),
                Name = "persisted",
                FileName = "persisted.png",
                ContentType = "image/png",
                Size = 500,
                StoragePath = "/uploads/persisted.png",
                PublicUrl = "/uploads/persisted.png",
                TenantId = tenantId,
            }
        );
        await db.SaveChangesAsync();

        var activeSessionDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            Guid.NewGuid().ToString()
        );
        var foreignSessionDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            Guid.NewGuid().ToString()
        );

        try
        {
            Directory.CreateDirectory(activeSessionDir);
            await File.WriteAllTextAsync(
                Path.Combine(activeSessionDir, "metadata.json"),
                JsonSerializer.Serialize(
                    new UploadSessionMetadata(tenantId, "part.png", "image/png", 1024, 2, null)
                )
            );
            await File.WriteAllBytesAsync(Path.Combine(activeSessionDir, "chunk_0"), new byte[300]);

            Directory.CreateDirectory(foreignSessionDir);
            await File.WriteAllTextAsync(
                Path.Combine(foreignSessionDir, "metadata.json"),
                JsonSerializer.Serialize(
                    new UploadSessionMetadata(
                        otherTenantId,
                        "other.png",
                        "image/png",
                        1024,
                        1,
                        null
                    )
                )
            );
            await File.WriteAllBytesAsync(
                Path.Combine(foreignSessionDir, "chunk_0"),
                new byte[900]
            );

            var reader = new MediaStorageUsageReader(db);
            var usedBytes = await reader.GetUsedStorageBytesAsync(tenantId);
            usedBytes.Should().Be(800);

            var staleMetaPath = Path.Combine(foreignSessionDir, "metadata.json");
            var staleChunkPath = Path.Combine(foreignSessionDir, "chunk_0");
            var oldUtc = DateTime.UtcNow.AddHours(-30);
            File.SetLastWriteTimeUtc(staleMetaPath, oldUtc);
            File.SetLastWriteTimeUtc(staleChunkPath, oldUtc);
            Directory.SetLastWriteTimeUtc(foreignSessionDir, oldUtc);

            var job = new MediaTempStagingCleanupJob(
                NullLogger<MediaTempStagingCleanupJob>.Instance
            );
            await job.ExecuteAsync();

            Directory.Exists(foreignSessionDir).Should().BeFalse();
            Directory.Exists(activeSessionDir).Should().BeTrue();
        }
        finally
        {
            TryDeleteDirectorySafe(activeSessionDir);
            TryDeleteDirectorySafe(foreignSessionDir);
        }
    }

    private static void TryDeleteDirectorySafe(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup issues in test teardown.
        }
    }

    private static void TryDeleteFileSafe(string? path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup issues in test teardown.
        }
    }
}
