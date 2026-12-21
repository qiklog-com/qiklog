export interface Snippet {
  id: string;
  label: string;
  file: string;
  code: string;
}

/** Where a log link lives. Matches the real API: POST https://qiklog.com/l returns this shape. */
export function linkUrl(linkId: string): string {
  return `https://qiklog.com/l/${linkId}`;
}

/** Samples taken from the docs (www/src/content/docs), so every one of them works against a real link. */
export function snippetsFor(url: string): Record<"curl" | "javascript" | "csharp" | "dotnet" | "serilog" | "browser" | "python" | "tail" | "raw", Snippet> {
  return {
    curl: {
      id: "curl",
      label: "curl",
      file: "terminal",
      code: `curl ${url} -d "it broke"`,
    },
    javascript: {
      id: "javascript",
      label: "Node.js",
      file: "server.js",
      code: `await fetch("${url}", { method: "POST", body: "it broke" });`,
    },
    csharp: {
      id: "csharp",
      label: "C#",
      file: "Program.cs",
      code: `await new HttpClient().PostAsync("${url}", new StringContent("it broke"));`,
    },
    python: {
      id: "python",
      label: "Python",
      file: "app.py",
      code: `import urllib.request
urllib.request.urlopen("${url}", data=b"it broke")`,
    },
    dotnet: {
      id: "dotnet",
      label: "ASP.NET Core",
      file: "Program.cs",
      code: `// dotnet add package QikLog.Extensions.Logging
builder.Logging.AddQikLog("${url}");

// every ILogger call now lands on your link
app.MapGet("/orders/{id}", (int id, ILogger<Program> log) =>
{
    log.LogInformation("Loading order {OrderId}", id);
    return Results.Ok();
});`,
    },
    serilog: {
      id: "serilog",
      label: "Serilog",
      file: "Program.cs",
      code: `// dotnet add package QikLog.Serilog
builder.Host.UseSerilog((context, config) => config
    .Enrich.FromLogContext()
    .WriteTo.QikLog("${url}"));`,
    },
    browser: {
      id: "browser",
      label: "Browser",
      file: "index.html",
      code: `<!-- every fetch gets an x-correlation-id and logs when it finishes -->
<script src="https://qiklog.com/browser/0.1/qiklog.js"
        data-qiklog="${url}"></script>`,
    },
    tail: {
      id: "tail",
      label: "Terminal tail",
      file: "terminal",
      code: `qiklog tail ${url}`,
    },
    raw: {
      id: "raw",
      label: "Plain text",
      file: "terminal",
      code: `curl "${url}/raw?last=50"`,
    },
  };
}
