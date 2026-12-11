using HamyarGhasst.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[Route("api/v1/api-keys")]
[Authorize(Roles = "SystemAdmin,OrganizationAdmin,Merchant")]
public sealed class ApiKeysController : ApiControllerBase
{
    private readonly ApiKeyService _service;

    public ApiKeysController(ApiKeyService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => FromResult(await _service.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateApiKeyRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateAsync(request, cancellationToken));

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
        => FromResult(await _service.RevokeAsync(id, cancellationToken));

    [HttpPost("{id:guid}/rotate")]
    public async Task<IActionResult> Rotate(Guid id, CancellationToken cancellationToken)
        => FromResult(await _service.RotateAsync(id, cancellationToken));
}
