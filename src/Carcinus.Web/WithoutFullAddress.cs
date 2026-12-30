using Serilog.Core;
using Serilog.Events;

namespace Carcinus.Web;

/// <summary>ASP.NET adds the whole address of the request to every line, and a monitoring service would keep it. The lines of this site name the address without what the caller put into it.</summary>
internal sealed class WithoutFullAddress : ILogEventEnricher
{
    public void Enrich(LogEvent line, ILogEventPropertyFactory properties) => line.RemovePropertyIfPresent("RequestPath");
}
