using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ScratchBoard.Api.Infrastructure;
using ScratchBoard.Managers;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Api.Controllers;

[ApiController]
[Route("api/items")]
public sealed class ItemsController(
    IScratchItemManager itemManager,
    IOptions<JsonOptions> jsonOptions) : ControllerBase
{

    [HttpGet]
    public async Task<ActionResult<ScratchItemListResponse>> List(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? category,
        [FromQuery] string? q,
        [FromQuery] string? sort,
        CancellationToken cancellationToken)
    {
        var query = new ScratchItemQuery(status, priority, category, q, sort);
        var result = await itemManager.ListAsync(query, cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? Ok(result.Value)
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ScratchItemDto>> GetById(
        string id,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return ApiProblemDetailsMapper.InvalidGuidResult(HttpContext);
        }

        var result = await itemManager.GetByIdAsync(parsedId, cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? Ok(result.Value)
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    [HttpPost]
    public async Task<ActionResult<ScratchItemDto>> Create(
        [FromBody] CreateScratchItemRequest request,
        CancellationToken cancellationToken)
    {
        var result = await itemManager.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        if (result.IsFailure)
        {
            return ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
        }

        var created = result.Value;
        return Created($"/api/items/{created.Id:D}", created);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ScratchItemDto>> Update(
        string id,
        [FromBody] UpdateScratchItemRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return ApiProblemDetailsMapper.InvalidGuidResult(HttpContext);
        }

        var result = await itemManager.UpdateAsync(parsedId, request, cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? Ok(result.Value)
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    [HttpPatch("{id}/toggle")]
    public async Task<ActionResult<ScratchItemDto>> Toggle(
        string id,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return ApiProblemDetailsMapper.InvalidGuidResult(HttpContext);
        }

        var (parsedBody, parseError) = await TryReadOptionalToggleBodyAsync(cancellationToken).ConfigureAwait(false);
        if (parseError is not null)
        {
            return parseError;
        }

        var result = await itemManager
            .ToggleCompleteAsync(parsedId, parsedBody, cancellationToken)
            .ConfigureAwait(false);

        return result.IsSuccess
            ? Ok(result.Value)
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    [HttpPatch("{id}/status")]
    public async Task<ActionResult<ScratchItemDto>> SetStatus(
        string id,
        [FromBody] UpdateScratchItemStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return ApiProblemDetailsMapper.InvalidGuidResult(HttpContext);
        }

        var result = await itemManager.UpdateStatusAsync(parsedId, request, cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? Ok(result.Value)
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(
        string id,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return ApiProblemDetailsMapper.InvalidGuidResult(HttpContext);
        }

        var result = await itemManager.DeleteAsync(parsedId, cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? NoContent()
            : ApiProblemDetailsMapper.ToActionResult(result.Error!, HttpContext);
    }

    private async Task<(ToggleScratchItemRequest? Body, ActionResult? Error)> TryReadOptionalToggleBodyAsync(
        CancellationToken cancellationToken)
    {
        if (Request.ContentLength == 0)
        {
            return (null, null);
        }

        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return (null, null);
        }

        try
        {
            var body = JsonSerializer.Deserialize<ToggleScratchItemRequest>(
                rawBody,
                jsonOptions.Value.JsonSerializerOptions);
            return (body, null);
        }
        catch (JsonException)
        {
            return (null, ApiProblemDetailsMapper.InvalidJsonBodyResult(
                HttpContext,
                "request",
                "Request body must be valid JSON with an optional integer 'version' field."));
        }
    }
}
