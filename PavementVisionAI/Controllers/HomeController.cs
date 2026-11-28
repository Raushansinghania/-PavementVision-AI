using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.Controllers;

public class HomeController : Controller
{
    private readonly IAIDetectionService _aiService;

    public HomeController(IAIDetectionService aiService)
    {
        _aiService = aiService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.MLHealth = await _aiService.CheckHealthAsync();
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
