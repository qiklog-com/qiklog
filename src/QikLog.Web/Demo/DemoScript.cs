using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Demo;

/// <summary>
/// One line in the simulate-traffic script. <paramref name="Request"/> says which request the
/// line belongs to (lines of one request share a correlation ID); null means none.
/// </summary>
public sealed record DemoScriptLine(LogLevel Level, string Message, int? Request = null);

/// <summary>
/// The fixed burst played by Simulate traffic: two requests the way the browser script,
/// ILogger and EF Core log them, so the tail shows them as request cards, then one line
/// that belongs to no request.
/// </summary>
public static class DemoScript
{
    /// <summary>Pause between scripted lines. Seven gaps stay under three seconds.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(375);

    /// <summary>Eight realistic lines, in send order.</summary>
    public static readonly IReadOnlyList<DemoScriptLine> Lines =
    [
        new(LogLevel.Info, "Loading orders for customer 42", Request: 0),
        new(LogLevel.Info,
            "Executed DbCommand (18ms) [Parameters=[@customerId='?' (DbType = Int32)], CommandType='Text', CommandTimeout='30']\n"
            + "SELECT \"o\".\"Id\", \"o\".\"Total\", \"o\".\"Status\"\n"
            + "FROM \"Orders\" AS \"o\"\n"
            + "WHERE \"o\".\"CustomerId\" = @customerId\n"
            + "ORDER BY \"o\".\"CreatedAt\" DESC",
            Request: 0),
        new(LogLevel.Info, "GET /api/orders 200 790ms", Request: 0),
        new(LogLevel.Info, "Charging card for order ord_18", Request: 1),
        new(LogLevel.Error,
            "Failed executing DbCommand (12ms) [Parameters=[@p0='?' (DbType = Int32), @p1='?' (Size = 6)], CommandType='Text', CommandTimeout='30']\n"
            + "UPDATE \"Inventory\" SET \"Held\" = \"Held\" - 1\n"
            + "WHERE \"Sku\" = @p1 AND \"OrderId\" = @p0",
            Request: 1),
        new(LogLevel.Error,
            "Checkout failed for order ord_18\n"
            + "System.NullReferenceException: Object reference not set to an instance of an object.\n"
            + "   at Shop.Checkout.ReleaseHoldAsync(Order order) in /src/Checkout.cs:line 41\n"
            + "   at Shop.CheckoutEndpoints.PostAsync(CheckoutRequest body) in /src/Program.cs:line 88",
            Request: 1),
        new(LogLevel.Error, "POST /checkout 500 1160ms", Request: 1),
        new(LogLevel.Critical, "checkout worker missed heartbeat")
    ];

    /// <summary>Number of requests in <see cref="Lines"/>.</summary>
    public static int RequestCount => Lines.Max(line => line.Request ?? -1) + 1;

    /// <summary>
    /// Fresh correlation IDs for one run, one per request, so each burst shows new cards.
    /// 26 characters from the ULID alphabet, like the browser script's IDs.
    /// </summary>
    public static IReadOnlyList<string> NewRequestIds()
    {
        const string alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        var ids = new string[RequestCount];
        for (var r = 0; r < ids.Length; r++)
        {
            ids[r] = string.Create(26, 0, static (id, _) =>
            {
                for (var i = 0; i < id.Length; i++)
                    id[i] = alphabet[Random.Shared.Next(alphabet.Length)];
            });
        }

        return ids;
    }
}
