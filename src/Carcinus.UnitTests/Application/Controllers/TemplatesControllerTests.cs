using Carcinus.Web.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Controllers;

public sealed class TemplatesControllerTests
{
    private readonly IWebHostEnvironment _env = Substitute.For<IWebHostEnvironment>();

    private TemplatesController CreateSut() => new(_env);

    private void UseIsolatedWebRoot()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carcinus-template-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _env.WebRootPath.Returns(path);
    }

    [Fact]
    public void Index_WithHtmlAccept_ReturnsView()
    {
        UseIsolatedWebRoot();
        string indexPath = Path.Combine(_env.WebRootPath, "templates", "index.json");
        Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
        System.IO.File.WriteAllText(indexPath,
            "{\"templates\":[{\"key\":\"test\",\"displayName\":\"Test\",\"description\":\"Desc\",\"agentType\":\"general\",\"supportedPlaceholders\":[],\"requiredPlaceholders\":[],\"version\":\"1.0\"}]}");

        TemplatesController sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        sut.Request.Headers.Accept = "text/html";

        IActionResult result = sut.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public void Index_WithJsonAccept_ReturnsIndexJson()
    {
        UseIsolatedWebRoot();
        string indexPath = Path.Combine(_env.WebRootPath, "templates", "index.json");
        Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
        System.IO.File.WriteAllText(indexPath, "{\"templates\":[]}");

        TemplatesController sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        sut.Request.Headers.Accept = "application/json";

        IActionResult result = sut.Index();

        result.Should().BeOfType<PhysicalFileResult>();
        PhysicalFileResult file = (PhysicalFileResult)result;
        file.ContentType.Should().Contain("application/json");
    }

    [Fact]
    public void GetTemplate_WhenExists_ReturnsFile()
    {
        UseIsolatedWebRoot();
        string tmplDir = Path.Combine(_env.WebRootPath, "templates");
        Directory.CreateDirectory(tmplDir);
        System.IO.File.WriteAllText(Path.Combine(tmplDir, "test.html"), "<html>{{title}}</html>");

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplate("test");

        result.Should().BeOfType<PhysicalFileResult>();
        PhysicalFileResult file = (PhysicalFileResult)result;
        file.ContentType.Should().Contain("text/html");
    }

    [Fact]
    public void GetTemplate_WhenMissing_ReturnsNotFound()
    {
        UseIsolatedWebRoot();

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplate("nonexistent");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public void GetTemplate_WithEmptyKey_ReturnsNotFound()
    {
        UseIsolatedWebRoot();

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplate("");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public void GetTemplate_WithPathTraversal_ReturnsNotFound()
    {
        UseIsolatedWebRoot();

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplate("../../windows/win.ini");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public void GetTemplate_WithSlashes_ReturnsNotFound()
    {
        UseIsolatedWebRoot();

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplate("evil/template");

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public void GetTemplateIndex_WhenExists_ReturnsFile()
    {
        UseIsolatedWebRoot();
        string indexPath = Path.Combine(_env.WebRootPath, "templates", "index.json");
        Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
        System.IO.File.WriteAllText(indexPath, "{\"templates\":[]}");

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplateIndex();

        result.Should().BeOfType<PhysicalFileResult>();
        PhysicalFileResult file = (PhysicalFileResult)result;
        file.ContentType.Should().Contain("application/json");
    }

    [Fact]
    public void GetTemplateIndex_WhenMissing_ReturnsNotFound()
    {
        UseIsolatedWebRoot();

        TemplatesController sut = CreateSut();
        IActionResult result = sut.GetTemplateIndex();

        result.Should().BeOfType<NotFoundResult>();
    }
}
