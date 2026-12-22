using Heartbeat.Server.Authentication;
using Heartbeat.Server.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Heartbeat.Server.Tests.Services;

public sealed class AuthorizationBoundaryTests
{
    public static TheoryData<Type> OwnerControllers => new()
    {
        typeof(AppController),
        typeof(CollectorController),
        typeof(DeviceController),
        typeof(InputEventController),
        typeof(KnowledgeController),
        typeof(MeController),
        typeof(MoodReflectionController),
        typeof(RecapController),
        typeof(ReportController),
        typeof(SegmentController),
        typeof(UsageController),
    };

    [Theory]
    [MemberData(nameof(OwnerControllers))]
    public void OwnerController_RequiresAuthentication(Type controllerType)
    {
        Assert.NotEmpty(controllerType.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));
    }

    [Fact]
    public void PublicProfileController_RemainsAnonymous()
    {
        Assert.Empty(typeof(PublicUserController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));
    }

    [Theory]
    [InlineData("POST", "/api/v1/segments", true)]
    [InlineData("POST", "/api/v1/devices/heartbeat", true)]
    [InlineData("GET", "/api/v1/devices", false)]
    [InlineData("GET", "/api/v1/reflections/daily", false)]
    [InlineData("POST", "/api/v1/reflections/1", false)]
    public void AgentCompatibility_IsRestrictedToIngestionRoutes(
        string method, string path, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.Headers[LocalAgentAuthenticationHandler.HardwareIdHeader] = "test-device";

        Assert.Equal(expected, LocalAgentAuthenticationHandler.IsIngestionRequest(context.Request));
    }
}
