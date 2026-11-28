using StarterKit.Models;
using Microsoft.AspNetCore.Mvc;

namespace StarterKit.Controllers;

public class DashboardController : BaseController
{
    public IActionResult Index() => View(Auth.User<User>()!);
}
