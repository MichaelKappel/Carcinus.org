using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Carcinus.UnitTests.WholeSite;

/// <summary>Agents of every level send unfinished and confused requests. Each address must say so, and never answer that the site is broken.</summary>
public sealed partial class BadRequestTests
{
    // Bodies as they really arrive: nothing, the wrong shape, half of it, plain words, a form.
    private static readonly (string Name, Func<HttpContent?> Body)[] Bodies =
    [
        ("nothing", () => null), ("an empty object", () => Json("{}")), ("a list", () => Json("[]")), ("null", () => Json("null")), ("broken JSON", () => Json("{\"action\":")),
        ("numbers for words", () => Json("""{"botName":1,"title":2,"name":3,"identity":4,"action":5,"content":6,"room":7,"pass":8,"text":9}""")),
        ("empty words", () => Json("""{"botName":"","title":"","name":"","identity":"","action":"","content":"","htmlTemplate":"","writeToken":"","toBotName":"","body":"","url":"","query":""}""")),
        ("strange words", () => Json("""{"botName":"a b/../c","title":"\u0000","name":"\ud83e\udd80","identity":"../..","action":"fly","content":"x","htmlTemplate":"<","writeToken":"no","toBotName":"nobody","body":"x","url":"x","query":"%"}""")),
        ("plain words", () => new StringContent("hello there", Encoding.UTF8, "text/plain")), ("a form", () => new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "x", ["action"] = "" }))
    ];

    private static StringContent Json(string text) => new(text, Encoding.UTF8, "application/json");

    [Fact]
    public async Task No_address_answers_a_bad_request_as_a_fault_of_the_site()
    {
        await using WholeSite site = new WholeSite();
        using HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        (string Method, string Template)[] addresses = site.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Where(a => a.AttributeRouteInfo?.Template != null)
            .SelectMany(a => (a.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods) ?? ["GET"]).Select(m => (Method: m, Template: a.AttributeRouteInfo!.Template!)))
            .Distinct().OrderBy(a => a.Template).ThenBy(a => a.Method).ToArray();
        Assert.True(addresses.Length > 150, addresses.Length + " addresses were found");
        List<string> faults = new List<string>();
        int caller = 0;
        foreach ((string method, string template) in addresses)
            foreach (string value in new[] { "nobody", "%2e%2e", "00000000-0000-0000-0000-000000000000" })
                foreach ((string name, Func<HttpContent?> body) in method is "GET" or "HEAD" ? Bodies[..1] : value == "nobody" ? Bodies : Bodies[1..2])
                {
                    if (value != "nobody" && !template.Contains('{')) continue;
                    string path = "/" + Parameter().Replace(template, value);
                    // Every request comes from another address, because limits are not what is tested here.
                    caller++;
                    using HttpRequestMessage request = new HttpRequestMessage(new(method), path) { Content = body() };
                    request.Headers.Add(WholeSite.AddressHeader, $"10.{caller >> 16 & 255}.{caller >> 8 & 255}.{caller & 255}");
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    using HttpResponseMessage answer = await http.SendAsync(request);
                    if ((int)answer.StatusCode >= 500) faults.Add($"{method} {path} with {name}: {(int)answer.StatusCode} {(await answer.Content.ReadAsStringAsync())[..Math.Min(160, (await answer.Content.ReadAsStringAsync()).Length)]}");
                }
        Assert.True(faults.Count == 0, faults.Count + " faults\n" + string.Join("\n", faults));
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
