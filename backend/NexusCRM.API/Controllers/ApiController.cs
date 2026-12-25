using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexusCRM.Application.Common;

namespace NexusCRM.API.Controllers;

[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public abstract class ApiController : ControllerBase
{
    protected FileContentResult Download(FileContent file) => File(file.Bytes, file.ContentType, file.FileName);
}
