using Microsoft.AspNetCore.Mvc;

// Not BladeStarterKit.Http.Controllers: an "Http" namespace would hide the Http client facade inside controllers.
namespace BladeStarterKit.Controllers;

public class HomeController : BaseController
{
    public IActionResult Index() => View(model: Config.Get<string>("app.name"));
}
