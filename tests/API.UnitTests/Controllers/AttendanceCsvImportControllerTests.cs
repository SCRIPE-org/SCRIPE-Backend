using System.Reflection;
using API.Controllers.DataTransfer;
using AstraFlow.Assertions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace API.UnitTests.Controllers;

public class AttendanceCsvImportControllerTests
{
    [Fact]
    public void Controller_ExposesBothCanonicalKebabCaseAndLegacyPascalCaseRoutes()
    {
        var routes = typeof(AttendanceCsvImportController)
            .GetCustomAttributes<RouteAttribute>()
            .Select(r => r.Template)
            .ToArray();

        routes.Should().Contain("api/v{version:apiVersion}/attendance-records");
        routes.Should().Contain("api/v{version:apiVersion}/AttendanceRecords");
    }

    [Theory]
    [InlineData(nameof(AttendanceCsvImportController.PreviewCsv), "import/preview")]
    [InlineData(nameof(AttendanceCsvImportController.ImportCsv), "import")]
    public void CsvEndpoints_RequireAttendanceImportPermission(string methodName, string expectedRoute)
    {
        var method = typeof(AttendanceCsvImportController).GetMethod(methodName);
        method.Should().NotBeNull();

        var postAttr = method!.GetCustomAttribute<HttpPostAttribute>();
        postAttr.Should().NotBeNull();
        postAttr!.Template.Should().Be(expectedRoute);

        var permAttr = method.GetCustomAttribute<PermissionRequiredAttribute>();
        permAttr.Should().NotBeNull();
        permAttr!.Permission.Should().Be("attendance-records.import");
    }
}
