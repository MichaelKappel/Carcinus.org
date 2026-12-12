using Microsoft.Data.SqlClient;

namespace Carcinus.Infrastructure.Persistence;

/// <summary>Extracts a SQL error number without exposing connection or command details.</summary>
public static class DatabaseFailureDetails
{
    public static int? GetSqlErrorNumber(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
                return sqlException.Number;
        }

        return null;
    }
}
