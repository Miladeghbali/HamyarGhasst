using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[ApiController]
[Route("api/v1/setup")]
public sealed class SetupController : ControllerBase
{
    private readonly ISetupService _setupService;
    private readonly ICurrentContext _current;

    public SetupController(ISetupService setupService, ICurrentContext current)
    {
        _setupService = setupService;
        _current = current;
    }

    [HttpGet("status")]
    [AllowAnonymous]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
        => Ok(await _setupService.GetStatusAsync(cancellationToken));

    [HttpPost("test-db")]
    [AllowAnonymous]
    public async Task<IActionResult> TestDatabase(
        [FromBody] TestDatabaseConnectionRequest request,
        CancellationToken cancellationToken)
    {
        var status = await _setupService.GetStatusAsync(cancellationToken);
        if (status.IsInitialized && (!_current.IsUserAuthenticated || _current.UserRole != UserRole.SystemAdmin))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "SETUP_LOCKED",
                message = "سامانه قبلاً راه‌اندازی شده است. تغییر تنظیمات فقط با حساب مدیر اصلی مجاز است."
            });
        }

        return Ok(await _setupService.TestDatabaseAsync(request, cancellationToken));
    }

    [HttpPost("apply")]
    [AllowAnonymous]
    public async Task<IActionResult> Apply(
        [FromBody] ApplySetupRequest request,
        CancellationToken cancellationToken)
    {
        var status = await _setupService.GetStatusAsync(cancellationToken);
        if (status.IsInitialized && (!_current.IsUserAuthenticated || _current.UserRole != UserRole.SystemAdmin))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                error = "SETUP_LOCKED",
                message = "سامانه قبلاً راه‌اندازی شده است. تغییر تنظیمات فقط با حساب مدیر اصلی مجاز است."
            });
        }

        try
        {
            return Ok(await _setupService.ApplySetupAsync(request, cancellationToken));
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                error = "SETUP_FAILED",
                message = ex.Message,
                correlationId = HttpContext.TraceIdentifier
            });
        }
    }
}
