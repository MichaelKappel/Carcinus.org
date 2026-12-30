using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.Internal;

namespace Carcinus.UnitTests.WholeSite;

// These tests run on SQLite, and the site runs on SQL Server. So every query is written a second time, by the provider of SQL Server and
// for its model. Nothing is sent anywhere. A query that SQL Server cannot be asked fails the test that uses it, and not the first visitor.
internal sealed class AlsoForSqlServer<T> : IQueryExpressionInterceptor where T : DbContext
{
    // One for all, because Entity Framework builds its services anew for every other instance.
    public static readonly AlsoForSqlServer<T> Same = new();
    private static int written;
    /// <summary>How many different queries were written so far. It shows that this check still works.</summary>
    public static int Written => Volatile.Read(ref written);

    public Expression QueryCompilationStarting(Expression query, QueryExpressionEventData data)
    {
        // The query that is written a second time comes by here as well.
        if (data.Context == null || data.Context.Database.IsSqlServer()) return query;
        using T other = (T)Activator.CreateInstance(typeof(T), new DbContextOptionsBuilder<T>().UseSqlServer("Server=unused").Options)!;
        Expression moved = new Move(other.Model).Visit(query);
        bool many = moved.Type.IsGenericType && moved.Type.IsAssignableTo(typeof(IQueryable)) && moved.Type.GetGenericArguments().Length == 1;
        Type result = many ? typeof(IAsyncEnumerable<>).MakeGenericType(moved.Type.GetGenericArguments()[0]) : typeof(Task<>).MakeGenericType(moved.Type);
        QueryCompilationContext context = other.GetService<IQueryCompilationContextFactory>().Create(true);
        try { typeof(QueryCompilationContext).GetMethod(nameof(QueryCompilationContext.CreateQueryExecutor))!.MakeGenericMethod(result).Invoke(context, [moved]); }
        catch (TargetInvocationException e) { throw new InvalidOperationException("SQL Server cannot be asked this: " + e.InnerException!.Message, e.InnerException); }
        Interlocked.Increment(ref written);
        return query;
    }

    // The same tables, in the model of the other provider.
    private sealed class Move(IModel model) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node) => node switch
        {
#pragma warning disable EF1001 // Entity Framework has no public name for a query that starts with SQL of its own.
            FromSqlQueryRootExpression sql => new FromSqlQueryRootExpression(model.FindEntityType(sql.EntityType.Name)!, sql.Sql, sql.Argument),
#pragma warning restore EF1001
            EntityQueryRootExpression root when root.GetType() == typeof(EntityQueryRootExpression) => new EntityQueryRootExpression(model.FindEntityType(root.EntityType.Name)!),
            _ => base.VisitExtension(node)
        };
    }
}
