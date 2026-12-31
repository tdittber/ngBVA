using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten;
using Npgsql;

namespace ngBVA.Service;

/// <summary>Fachliche Fehler werden zu 409 mit lesbarer Meldung, ein ausgefallener Druckdienst zu 503, alles andere bleibt ein 500.</summary>
public class FehlerBehandlung(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public static string? Meldung(Exception fehler) => fehler switch
    {
        RegelverletzungException e => e.Message,
        DruckFehler e => e.Message,
        DbUpdateException { InnerException: PostgresException pg } => pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => "Der Eintrag ist bereits vorhanden.",
            PostgresErrorCodes.ForeignKeyViolation => "Ein verwiesener Datensatz ist nicht vorhanden.",
            PostgresErrorCodes.CheckViolation => "Die Angaben passen nicht zusammen.",
            _ => null,
        },
        _ => null,
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (Meldung(exception) is not { } meldung)
            return false;
        http.Response.StatusCode = exception is DruckFehler ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new()
        {
            HttpContext = http,
            ProblemDetails = { Status = http.Response.StatusCode, Detail = meldung },
        });
    }
}
