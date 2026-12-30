using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// A browser without scripts: it keeps the cookies, and sends forms with their token. It doesn't follow redirects.
/// </summary>
public sealed class Client(string address) : IDisposable
{
    private readonly CookieContainer _cookies = new();
    private HttpClient? _http;
    private string? _token;

    public HttpClient Http => _http ??= new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = _cookies })
    {
        BaseAddress = new Uri(address),
    };

    public IEnumerable<Cookie> Cookies => _cookies.GetCookies(new Uri(address));

    public async Task<bool> SignIn(string email, string password)
    {
        var response = await Post("/Login/Login", new() { ["Email"] = email, ["Password"] = password }, tokenPage: "/login");
        // The token belongs to the user
        _token = null;
        return response.StatusCode == HttpStatusCode.Redirect;
    }

    /// <summary>The page, which has to be there</summary>
    public async Task<string> GetPage(string url)
    {
        using var response = await Http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    public Task<HttpResponseMessage> Get(string url) => Http.GetAsync(url);

    /// <param name="extra">For fields with the same name, like a list of checkboxes</param>
    public Task<HttpResponseMessage> Post(string url, Dictionary<string, string> fields, string? referrer = null, string tokenPage = "/tags", IEnumerable<(string Name, string Value)>? extra = null)
    {
        return Send(url, new FormUrlEncodedContent(fields.Concat((extra ?? []).Select(x => new KeyValuePair<string, string>(x.Name, x.Value)))), referrer, tokenPage);
    }

    public Task<HttpResponseMessage> GetPart(string url, long from, long to)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Range = new(from, to);
        return Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostFile(string url, string field, byte[] content, string fileName, Dictionary<string, string>? fields = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), field, fileName } };
        foreach (var (name, value) in fields ?? [])
            form.Add(new StringContent(value), name);
        return Send(url, form, null, "/tags");
    }

    private async Task<HttpResponseMessage> Send(string url, HttpContent content, string? referrer, string tokenPage)
    {
        _token ??= await GetToken(tokenPage);
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Add("X-CSRF-TOKEN", _token);
        if (referrer != null)
            request.Headers.Referrer = new Uri(new Uri(address), referrer);
        return await Http.SendAsync(request);
    }

    private async Task<string> GetToken(string page)
    {
        var match = Regex.Match(await GetPage(page), "__RequestVerificationToken[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"There is no token on {page}.");
        return match.Groups[1].Value;
    }

    /// <summary>A request of another program: no cookies, but a key</summary>
    public static async Task<HttpResponseMessage> Api(string address, HttpMethod method, string url, string? key, object? body = null)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(address) };
        var request = new HttpRequestMessage(method, url) { Content = body == null ? null : JsonContent.Create(body) };
        if (key != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return await http.SendAsync(request);
    }

    public void Dispose() => _http?.Dispose();
}
