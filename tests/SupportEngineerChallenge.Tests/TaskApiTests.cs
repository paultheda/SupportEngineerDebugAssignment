using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace SupportEngineerChallenge.Tests;

public class TaskApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TaskApiTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateTask_ShouldReturn201_WhenValid()
    {
        var client = _factory.CreateClient();

        var req = new { userId = "user-001", title = "Test task" };

        client.DefaultRequestHeaders.Add("X-Client-Timestamp", DateTime.UtcNow.ToString("O"));

        var res = await client.PostAsJsonAsync("/api/tasks", req);

        res.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ListTasks_ShouldReturnOnlyRequestedUser()
    {
        var client = _factory.CreateClient();

        var user1 = await client.GetFromJsonAsync<List<TaskDto>>("/api/tasks?userId=user-001&limit=50");
        user1.Should().NotBeNull();
        user1!.Should().OnlyContain(t => t.UserId == "user-001");
    }

    // Regression: previously threw FormatException -> 500 when header was absent
    [Fact]
    public async Task CreateTask_ShouldReturn201_WhenTimestampHeaderMissing()
    {
        var client = _factory.CreateClient();
        var req = new { userId = "user-001", title = "Task without timestamp" };

        var res = await client.PostAsJsonAsync("/api/tasks", req);

        res.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // Regression: previously threw FormatException -> 500 when header was empty string
    [Fact]
    public async Task CreateTask_ShouldReturn201_WhenTimestampHeaderEmpty()
    {
        var client = _factory.CreateClient();
        var req = new { userId = "user-001", title = "Task with empty timestamp" };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Content = JsonContent.Create(req)
        };
        request.Headers.TryAddWithoutValidation("X-Client-Timestamp", "");

        var res = await client.SendAsync(request);

        res.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // Verifies the list endpoint returns tasks sorted newest first (ORDER BY CreatedAt DESC)
    [Fact]
    public async Task ListTasks_ShouldReturnNewestFirst()
    {
        var client = _factory.CreateClient();
        var tasks = await client.GetFromJsonAsync<List<TaskDto>>("/api/tasks?userId=user-001&limit=50");
        tasks.Should().NotBeNull();
        tasks!.Should().BeInDescendingOrder(t => t.CreatedAt);
    }
    // Verifies the limit parameter is respected — previously the full table was loaded regardless of limit
    [Fact]
    public async Task ListTasks_ShouldRespectLimit()
    {
        var client = _factory.CreateClient();
        var tasks = await client.GetFromJsonAsync<List<TaskDto>>("/api/tasks?userId=user-001&limit=5");
        tasks.Should().NotBeNull();
        tasks!.Count.Should().BeLessOrEqualTo(5);
}

    public record TaskDto(int Id, string UserId, string Title, string Status, DateTime CreatedAt, DateTime UpdatedAt);
}