using Carcinus.Domain;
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
        key = key.Trim().ToLowerInvariant();
        // It becomes the name of a file.
        if (!Slug.IsValid(key)) return NotFound();

        string filePath = Path.Combine(_env.WebRootPath, "templates", $"{key}.html");
        if (!System.IO.File.Exists(filePath))
            return NotFound();

        return PhysicalFile(filePath, "text/html; charset=utf-8");
    }

    /// <summary>Machine-readable template library JSON.</summary>
    [HttpGet("templates/index.json")]
    public IActionResult GetTemplateIndex()
    {
        string indexPath = Path.Combine(_env.WebRootPath, "templates", "index.json");
        if (!System.IO.File.Exists(indexPath))
            return NotFound();

        return PhysicalFile(indexPath, "application/json; charset=utf-8");
    }
}
