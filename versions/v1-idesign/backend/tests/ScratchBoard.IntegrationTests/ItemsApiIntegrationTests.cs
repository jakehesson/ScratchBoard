using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScratchBoard.Managers;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.IntegrationTests;

public sealed class ItemsApiIntegrationTests : IAsyncLifetime
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "scratchboard-api-tests",
        Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(_tempDir, "scratchboard.db");

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        return Task.CompletedTask;
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                $"Data Source={DbPath};Cache=Shared;Default Timeout=5;Pooling=True");
        });

    [Fact]
    public async Task HealthEndpoint_Returns200Healthy()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var health = await response.Content.ReadFromJsonAsync<HealthStatusDto>();
        Assert.NotNull(health);
        Assert.Equal("Healthy", health.Status);
        Assert.Equal("Healthy", health.Checks["database"]);
    }

    [Fact]
    public async Task FullCrudLifecycle_Filters_Sorts_AndPersistsAcrossHostRestart()
    {
        Guid createdId;

        await using (var factory = CreateFactory())
        using (var client = factory.CreateClient())
        {
            // 1. Create via POST -> 201 Created + Location
            var createResponse = await client.PostAsJsonAsync("/api/items", new
            {
                title = "  Build IDesign API  ",
                description = "  Verify WAL mode and concurrency  ",
                status = "open",
                priority = "high",
                category = "Backend",
                tags = new[] { "dotnet", "SQLite", "DOTNET", "  " }
            });

            Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
            var created = await createResponse.Content.ReadFromJsonAsync<ScratchItemDto>();
            Assert.NotNull(created);
            createdId = created.Id;
            Assert.Equal($"/api/items/{createdId:D}", createResponse.Headers.Location?.ToString());
            Assert.Equal("Build IDesign API", created.Title);
            Assert.Equal(ItemStatus.Open, created.Status);
            Assert.False(created.IsCompleted);
            Assert.Equal(ItemPriority.High, created.Priority);
            Assert.Equal(["dotnet", "SQLite"], created.Tags);
            Assert.Equal(1, created.Version);

            // Seed two more items to verify filtering, search (including tag-only match), and sorting.
            await client.PostAsJsonAsync("/api/items", new
            {
                title = "Alpha Angular UI",
                description = "Foldable layout",
                status = "in_progress",
                priority = "medium",
                category = "Frontend",
                tags = new[] { "angular", "zfold7" }
            });
            await client.PostAsJsonAsync("/api/items", new
            {
                title = "Compose stack check",
                description = "Verify port 8081",
                status = "done",
                priority = "low",
                category = "Ops",
                tags = new[] { "docker" }
            });

            // 2. Search across tags (must match 'zfold7' tag, and NOT match JSON syntax '[').
            var tagSearch = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items?q=zfold");
            Assert.NotNull(tagSearch);
            Assert.Single(tagSearch.Items);
            Assert.Equal("Alpha Angular UI", tagSearch.Items[0].Title);
            Assert.Equal(3, tagSearch.Counts.Total);
            Assert.Equal(1, tagSearch.Counts.Open);
            Assert.Equal(1, tagSearch.Counts.InProgress);
            Assert.Equal(1, tagSearch.Counts.Done);
            Assert.Equal(1, tagSearch.Counts.HighPriorityOpen);
            Assert.Equal(["Backend", "Frontend", "Ops"], tagSearch.Categories);

            var bracketSearch = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items?q=[");
            Assert.NotNull(bracketSearch);
            Assert.Empty(bracketSearch.Items);

            // 3. Sort modes
            var byPriority = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items?sort=priority_desc");
            Assert.Equal(["Build IDesign API", "Alpha Angular UI", "Compose stack check"],
                byPriority!.Items.Select(x => x.Title));

            var byStatus = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items?sort=status_asc");
            Assert.Equal(["Build IDesign API", "Alpha Angular UI", "Compose stack check"],
                byStatus!.Items.Select(x => x.Title));

            var byTitle = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items?sort=title_asc");
            Assert.Equal(["Alpha Angular UI", "Build IDesign API", "Compose stack check"],
                byTitle!.Items.Select(x => x.Title));

            // 4. GET by ID
            var fetched = await client.GetFromJsonAsync<ScratchItemDto>($"/api/items/{createdId}");
            Assert.NotNull(fetched);
            Assert.Equal(createdId, fetched.Id);

            // 5. PUT update -> version 2
            var putResponse = await client.PutAsJsonAsync($"/api/items/{createdId}", new
            {
                title = "Build IDesign API v2",
                description = (string?)null,
                status = "in_progress",
                priority = "high",
                category = "Backend",
                tags = new[] { "dotnet", "sqlite" },
                version = 1
            });
            Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);
            var updated = await putResponse.Content.ReadFromJsonAsync<ScratchItemDto>();
            Assert.NotNull(updated);
            Assert.Equal(2, updated.Version);
            Assert.Equal(ItemStatus.InProgress, updated.Status);
            Assert.Null(updated.CompletedAt);

            // 6. PATCH toggle with no body -> marks done (version 3)
            var toggleNoBody = await client.PatchAsync($"/api/items/{createdId}/toggle", content: null);
            Assert.Equal(HttpStatusCode.OK, toggleNoBody.StatusCode);
            var toggled1 = await toggleNoBody.Content.ReadFromJsonAsync<ScratchItemDto>();
            Assert.NotNull(toggled1);
            Assert.Equal(ItemStatus.Done, toggled1.Status);
            Assert.True(toggled1.IsCompleted);
            Assert.NotNull(toggled1.CompletedAt);
            Assert.Equal(3, toggled1.Version);

            // 7. PATCH toggle with explicit version -> reopens (version 4)
            var toggleWithVersion = await client.PatchAsJsonAsync(
                $"/api/items/{createdId}/toggle",
                new { version = 3 });
            Assert.Equal(HttpStatusCode.OK, toggleWithVersion.StatusCode);
            var toggled2 = await toggleWithVersion.Content.ReadFromJsonAsync<ScratchItemDto>();
            Assert.NotNull(toggled2);
            Assert.Equal(ItemStatus.Open, toggled2.Status);
            Assert.False(toggled2.IsCompleted);
            Assert.Null(toggled2.CompletedAt);
            Assert.Equal(4, toggled2.Version);

            // 8. PATCH status -> done (version 5)
            var statusResponse = await client.PatchAsJsonAsync(
                $"/api/items/{createdId}/status",
                new { status = "done", version = 4 });
            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            var statusDone = await statusResponse.Content.ReadFromJsonAsync<ScratchItemDto>();
            Assert.NotNull(statusDone);
            Assert.Equal(5, statusDone.Version);
            Assert.NotNull(statusDone.CompletedAt);
        }

        // 9. Restart host against the same SQLite file and confirm persistence + DELETE
        SqliteConnection.ClearAllPools();
        await using (var restartedFactory = CreateFactory())
        using (var client = restartedFactory.CreateClient())
        {
            var persisted = await client.GetFromJsonAsync<ScratchItemDto>($"/api/items/{createdId}");
            Assert.NotNull(persisted);
            Assert.Equal("Build IDesign API v2", persisted.Title);
            Assert.Equal(5, persisted.Version);
            Assert.Equal(ItemStatus.Done, persisted.Status);

            var deleteResponse = await client.DeleteAsync($"/api/items/{createdId}");
            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            var afterDelete = await client.GetAsync($"/api/items/{createdId}");
            Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
        }
    }

    [Fact]
    public async Task ErrorContracts_ReturnRfc7807ProblemDetails_For400_404_409()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // 400 on invalid UUID
        var badGuid = await client.GetAsync("/api/items/not-a-guid");
        Assert.Equal(HttpStatusCode.BadRequest, badGuid.StatusCode);
        Assert.Equal("application/problem+json", badGuid.Content.Headers.ContentType?.MediaType);
        var badGuidProblem = await badGuid.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(400, badGuidProblem?.Status);

        // 400 on invalid enum string in JSON body
        using var badEnumContent = new StringContent(
            """{"title":"Test","status":"bogus_status"}""",
            Encoding.UTF8,
            "application/json");
        var badEnum = await client.PostAsync("/api/items", badEnumContent);
        Assert.Equal(HttpStatusCode.BadRequest, badEnum.StatusCode);
        Assert.Equal("application/problem+json", badEnum.Content.Headers.ContentType?.MediaType);

        // 400 on invalid query parameter
        var badQuery = await client.GetAsync("/api/items?sort=invalid_sort");
        Assert.Equal(HttpStatusCode.BadRequest, badQuery.StatusCode);

        // 404 on missing item
        var missing = await client.GetAsync($"/api/items/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        var notFoundProblem = await missing.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Item not found", notFoundProblem?.Title);

        // Create item and test 409 Conflict on PUT, PATCH /toggle, and PATCH /status
        var created = await (await client.PostAsJsonAsync("/api/items", new { title = "Conflict item" }))
            .Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(created);

        // Advance version to 2
        var advanced = await client.PatchAsJsonAsync($"/api/items/{created.Id}/status", new { status = "in_progress", version = 1 });
        Assert.Equal(HttpStatusCode.OK, advanced.StatusCode);

        // Stale PUT (version 1) -> 409
        var conflictPut = await client.PutAsJsonAsync($"/api/items/{created.Id}", new
        {
            title = "Stale edit",
            status = "done",
            priority = "high",
            version = 1
        });
        Assert.Equal(HttpStatusCode.Conflict, conflictPut.StatusCode);
        Assert.Equal("application/problem+json", conflictPut.Content.Headers.ContentType?.MediaType);
        var conflictProblem = await conflictPut.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(409, conflictProblem?.Status);
        Assert.Equal("Concurrency conflict", conflictProblem?.Title);

        // Stale PATCH /toggle (version 1) -> 409
        var conflictToggle = await client.PatchAsJsonAsync($"/api/items/{created.Id}/toggle", new { version = 1 });
        Assert.Equal(HttpStatusCode.Conflict, conflictToggle.StatusCode);

        // Stale PATCH /status (version 1) -> 409
        var conflictStatus = await client.PatchAsJsonAsync($"/api/items/{created.Id}/status", new { status = "done", version = 1 });
        Assert.Equal(HttpStatusCode.Conflict, conflictStatus.StatusCode);
    }

    [Fact]
    public async Task RawJsonContract_SerializesCamelCaseAndExactSnakeCaseEnums()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/items", new
        {
            title = "Wire check",
            status = "in_progress",
            priority = "low"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var rawJson = await createResponse.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;

        Assert.Equal("Wire check", root.GetProperty("title").GetString());
        Assert.Equal("in_progress", root.GetProperty("status").GetString());
        Assert.False(root.GetProperty("isCompleted").GetBoolean());
        Assert.Equal("low", root.GetProperty("priority").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.EndsWith("Z", root.GetProperty("createdAt").GetString());
        Assert.EndsWith("Z", root.GetProperty("updatedAt").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task ToggleEndpoint_UsesMvcJsonOptions_RejectsStringVersionWith400_AndAllowsEmptyOrNumericBody()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/items", new { title = "Toggle JSON parity" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(created);
        Assert.Equal(1, created.Version);

        // String-for-integer version must be rejected identically on PUT ([FromBody]) and PATCH /toggle (IOptions<JsonOptions>).
        using var stringVersionPutContent = new StringContent(
            """{"title":"Toggle JSON parity","status":"open","priority":"medium","version":"1"}""",
            Encoding.UTF8,
            "application/json");
        var badPut = await client.PutAsync($"/api/items/{created.Id}", stringVersionPutContent);
        Assert.Equal(HttpStatusCode.BadRequest, badPut.StatusCode);
        Assert.Equal("application/problem+json", badPut.Content.Headers.ContentType?.MediaType);

        using var stringVersionContent = new StringContent(
            """{"version":"1"}""",
            Encoding.UTF8,
            "application/json");
        var badToggle = await client.PatchAsync($"/api/items/{created.Id}/toggle", stringVersionContent);
        Assert.Equal(HttpStatusCode.BadRequest, badToggle.StatusCode);
        Assert.Equal("application/problem+json", badToggle.Content.Headers.ContentType?.MediaType);
        var problem = await badToggle.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(400, problem?.Status);

        // Empty body succeeds (version 2, completed).
        var emptyBodyToggle = await client.PatchAsync($"/api/items/{created.Id}/toggle", content: null);
        Assert.Equal(HttpStatusCode.OK, emptyBodyToggle.StatusCode);
        var toggled1 = await emptyBodyToggle.Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(toggled1);
        Assert.Equal(2, toggled1.Version);
        Assert.True(toggled1.IsCompleted);

        // Numeric version succeeds (version 3, reopened).
        var numericToggle = await client.PatchAsJsonAsync($"/api/items/{created.Id}/toggle", new { version = 2 });
        Assert.Equal(HttpStatusCode.OK, numericToggle.StatusCode);
        var toggled2 = await numericToggle.Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(toggled2);
        Assert.Equal(3, toggled2.Version);
        Assert.False(toggled2.IsCompleted);
    }

    [Fact]
    public async Task ProductionUnhandledException_ReturnsSanitized500ProblemDetails_WithTraceId()
    {
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IScratchItemManager>();
                services.AddScoped<IScratchItemManager, ThrowingScratchItemManager>();
            });
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/items");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var rawBody = await response.Content.ReadAsStringAsync();
        var problem = JsonSerializer.Deserialize<ProblemDetails>(rawBody, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
        Assert.Equal("An unexpected error occurred.", problem.Title);
        Assert.True(problem.Extensions.TryGetValue("traceId", out var traceIdObj));
        Assert.False(string.IsNullOrWhiteSpace(traceIdObj?.ToString()));
        Assert.Contains("traceId", problem.Detail, StringComparison.OrdinalIgnoreCase);

        Assert.DoesNotContain("Sensitive internal failure", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret-token-leak", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("InvalidOperationException", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ThrowingScratchItemManager", rawBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConcurrentHttpRequests_HandleParallelWritesAndDeterministicVersionRaces()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // 1. 10 concurrent POST /api/items requests must all succeed under SQLite WAL + busy_timeout.
        var createTasks = Enumerable.Range(1, 10).Select(i =>
            client.PostAsJsonAsync("/api/items", new
            {
                title = $"Concurrent item {i}",
                priority = "medium",
                status = "open",
                category = "Load"
            }));

        var createResponses = await Task.WhenAll(createTasks);
        Assert.All(createResponses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

        var list = await client.GetFromJsonAsync<ScratchItemListResponse>("/api/items");
        Assert.NotNull(list);
        Assert.Equal(10, list.TotalCount);

        // 2. 8 concurrent PUT /api/items/{id} requests racing on version 1 -> 1x 200 OK (v2) + 7x 409 Conflict.
        var targetItem = await createResponses[0].Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(targetItem);
        Assert.Equal(1, targetItem.Version);

        var raceTasks = Enumerable.Range(1, 8).Select(i =>
            client.PutAsJsonAsync($"/api/items/{targetItem.Id}", new
            {
                title = $"Race winner {i}",
                status = "in_progress",
                priority = "high",
                category = "Load",
                version = 1
            }));

        var raceResponses = await Task.WhenAll(raceTasks);
        var successes = raceResponses.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
        var conflicts = raceResponses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();

        Assert.Single(successes);
        Assert.Equal(7, conflicts.Count);

        var winnerDto = await successes[0].Content.ReadFromJsonAsync<ScratchItemDto>();
        Assert.NotNull(winnerDto);
        Assert.Equal(2, winnerDto.Version);

        foreach (var conflict in conflicts)
        {
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
            var problem = await conflict.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal(409, problem?.Status);
            Assert.Equal("Concurrency conflict", problem?.Title);
        }
    }

    private sealed class ThrowingScratchItemManager : IScratchItemManager
    {
        public Task<Result<ScratchItemListResponse>> ListAsync(ScratchItemQuery query, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Sensitive internal failure secret-token-leak");

        public Task<Result<ScratchItemDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<ScratchItemDto>> CreateAsync(CreateScratchItemRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<ScratchItemDto>> UpdateAsync(Guid id, UpdateScratchItemRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<ScratchItemDto>> ToggleCompleteAsync(Guid id, ToggleScratchItemRequest? request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<ScratchItemDto>> UpdateStatusAsync(Guid id, UpdateScratchItemStatusRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
