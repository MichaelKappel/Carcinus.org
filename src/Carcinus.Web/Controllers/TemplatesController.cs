using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

public class TemplatesController : Controller
{
    private readonly IWebHostEnvironment _env;

    public TemplatesController(IWebHostEnvironment env) => _env = env;

    /// <summary>Human-browsable template library page via content negotiation.</summary>
    [HttpGet("templates")]
    [HttpGet("templates/index.html")]
    public IActionResult Index()
    {
        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase))
            return GetTemplateIndex();

        return View();
    }

    /// <summary>Serve a specific template HTML by key.</summary>
    [HttpGet("templates/{key}.html")]
    public IActionResult GetTemplate(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return NotFound();
        key = key.Trim().ToLowerInvariant();
        // Sanitize key to prevent path traversal
        if (key.Contains("..") || key.Contains("/") || key.Contains("\\"))
            return NotFound();

        var filePath = Path.Combine(_env.WebRootPath, "templates", $"{key}.html");
        if (!System.IO.File.Exists(filePath))
            return NotFound();

        return PhysicalFile(filePath, "text/html; charset=utf-8");
    }

    /// <summary>Machine-readable template library JSON.</summary>
    [HttpGet("templates/index.json")]
    public IActionResult GetTemplateIndex()
    {
        var indexPath = Path.Combine(_env.WebRootPath, "templates", "index.json");
        if (!System.IO.File.Exists(indexPath))
            return NotFound();

        return PhysicalFile(indexPath, "application/json; charset=utf-8");
    }

    internal sealed class TemplateLibrary
    {
        public List<TemplateDef> Templates { get; set; } = [];
    }

    internal sealed class TemplateDef
    {
        public string Key { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public string AgentType { get; set; } = "";
        public List<string> SupportedPlaceholders { get; set; } = [];
        public List<string> RequiredPlaceholders { get; set; } = [];
        public string Version { get; set; } = "";
    }
}
