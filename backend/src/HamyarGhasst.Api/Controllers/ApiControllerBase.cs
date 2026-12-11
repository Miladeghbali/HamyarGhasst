using HamyarGhasst.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult FromResult<T>(AppResult<T> result)
    {
        if (result.IsSuccess)
            return Ok(result.Value);

        var err = result.Error!;
        return StatusCode(err.StatusCode, new
        {
            error = err.Code,
            message = err.Message,
            correlationId = HttpContext.TraceIdentifier
        });
    }
}
