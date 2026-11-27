using BladeStarterKit.Models;
using Microsoft.AspNetCore.Mvc;

namespace BladeStarterKit.Controllers;

public class DashboardController : BaseController
{
    public IActionResult Index() => View(Auth.User<User>()!);
}
