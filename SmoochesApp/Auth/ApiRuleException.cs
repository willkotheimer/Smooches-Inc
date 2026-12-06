using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SmoochesApp.Auth;

/// <summary>
/// A business rule was broken (e.g. ordering from someone who isn't your partner).
/// Thrown by services; <see cref="ApiRuleExceptionFilter"/> turns it into
/// <c>{ "error": message }</c> with the given status code.
/// </summary>
public class ApiRuleException : Exception
{
    public int StatusCode { get; }

    public ApiRuleException(int statusCode, string message) : base(message) => StatusCode = statusCode;

    public static ApiRuleException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
    public static ApiRuleException Forbidden(string message) => new(StatusCodes.Status403Forbidden, message);
    public static ApiRuleException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}

public class ApiRuleExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ApiRuleException rule)
        {
            context.Result = new ObjectResult(new { error = rule.Message }) { StatusCode = rule.StatusCode };
            context.ExceptionHandled = true;
        }
    }
}
