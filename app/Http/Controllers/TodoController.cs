using Microsoft.AspNetCore.Mvc;

namespace StarterKit.Controllers;

public class TodoController : BaseController
{
    public IActionResult Index() => View("todos/Index");
}
