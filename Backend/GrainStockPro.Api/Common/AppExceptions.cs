using System.Net;

namespace GrainStockPro.Api.Common;

public class AppException : Exception
{
    public HttpStatusCode StatusCode { get; }

    public AppException(string message, HttpStatusCode statusCode = HttpStatusCode.BadRequest)
        : base(message)
    {
        StatusCode = statusCode;
    }
}

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Invalid credentials or session expired.")
        : base(message, HttpStatusCode.Unauthorized) { }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.")
        : base(message, HttpStatusCode.Forbidden) { }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message = "Requested resource was not found.")
        : base(message, HttpStatusCode.NotFound) { }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message = "A record with the same unique value already exists.")
        : base(message, HttpStatusCode.Conflict) { }
}
