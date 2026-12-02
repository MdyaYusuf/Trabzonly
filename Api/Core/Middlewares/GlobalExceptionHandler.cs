using System.Text.Json;
using Api.Core.Exceptions;
using Api.Core.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Api.Core.Middlewares;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> _logger) : IExceptionHandler
{
  private static readonly JsonSerializerOptions _jsonOptions = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
  };

  private const int ClientClosedRequestStatusCode = 499;

  public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
  {
    if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
    {
      _logger.LogDebug("İstek istemci tarafından iptal edildi. Path: {Path}", httpContext.Request.Path);
      httpContext.Response.StatusCode = ClientClosedRequestStatusCode;

      return true;
    }

    bool isConflict = exception is DbUpdateConcurrencyException;

    var statusCode = exception switch
    {
      NotFoundException => StatusCodes.Status404NotFound,
      AuthorizationException => StatusCodes.Status401Unauthorized,
      ForbiddenException => StatusCodes.Status403Forbidden,
      BusinessException => StatusCodes.Status400BadRequest,
      ValidationException => StatusCodes.Status400BadRequest,
      _ when isConflict => StatusCodes.Status409Conflict,
      _ => StatusCodes.Status500InternalServerError
    };

    if (statusCode >= StatusCodes.Status500InternalServerError)
    {
      _logger.LogError(exception, "İşlenmeyen hata. Path: {Path}", httpContext.Request.Path);
    }
    else if (exception is not ValidationException)
    {
      _logger.LogWarning(
        "İstek başarısız. StatusCode: {StatusCode}. Path: {Path}",
        statusCode,
        httpContext.Request.Path);
    }

    var response = new ReturnModel<NoData>
    {
      Success = false,
      Message = statusCode switch
      {
        StatusCodes.Status500InternalServerError => "Sistem kaynaklı bir hata oluştu.",
        StatusCodes.Status409Conflict => "Bu işlem eşzamanlı bir çakışma nedeniyle tamamlanamadı. Lütfen tekrar deneyin.",
        _ => exception.Message
      },
      StatusCode = statusCode
    };

    if (exception is ValidationException validationException)
    {
      response.Message = "Validasyon hataları oluştu.";
      response.Errors = validationException.Errors.Select(x => x.ErrorMessage).ToList();
    }

    httpContext.Response.ContentType = "application/json";
    httpContext.Response.StatusCode = statusCode;

    await httpContext.Response.WriteAsync(JsonSerializer.Serialize(response, _jsonOptions), cancellationToken);

    return true;
  }
}
