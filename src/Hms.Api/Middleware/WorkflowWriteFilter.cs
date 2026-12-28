using Microsoft.AspNetCore.Mvc.Filters;
using MongoDB.Driver;

namespace Hms.Api.Middleware;

// The local MongoDB is standalone. Serialize short, multi-document workflow
// decisions across app instances. The owner condition protects a renewed lease
// from a late release and expiry allows recovery after a crashed process.
public sealed class WorkflowWriteFilter(IMongoDatabase db) : IAsyncActionFilter
{
    private sealed record Lease(string Id, string Owner, DateTime Until);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var controller = context.RouteData.Values["controller"] as string;
        var action = context.RouteData.Values["action"]?.ToString()?.Replace("Async", "");
        var key = controller switch
        {
            "Patients" => "registration",
            "Auth" when action == "Register" => "registration",
            "Users" when action == "SetActive" => "availability",
            "Invoices" when action == "Pay" => "availability",
            "Emergency" when action == "Update" => "availability",
            "Doctors" or "Holidays" or "Departments" or "Appointments" => "availability",
            "MedicalRecords" or "Consultations" => "clinical",
            _ => null
        };
        if (HttpMethods.IsGet(request.Method) || key == null)
        {
            await next();
            return;
        }

        var locks = db.GetCollection<Lease>("schedulingLocks");
        var owner = Guid.NewGuid().ToString("N");
        for (var attempt = 0; ; attempt++)
        {
            var now = DateTime.UtcNow;
            try
            {
                await locks.ReplaceOneAsync(x => x.Id == key && x.Until <= now,
                    new Lease(key, owner, now.AddMinutes(2)), new ReplaceOptions { IsUpsert = true },
                    request.HttpContext.RequestAborted);
                break;
            }
            catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                if (attempt >= 30) throw ApiException.Conflict("Availability is changing. Refresh and retry.");
                await Task.Delay(40, request.HttpContext.RequestAborted);
            }
        }

        try { await next(); }
        finally { await locks.DeleteOneAsync(x => x.Id == key && x.Owner == owner); }
    }
}
