using Microsoft.AspNetCore.Mvc;
using StarterKit.Models;

namespace StarterKit.Controllers;

public class NotificationController : BaseController
{
    // The list is a live component (app/Live/NotificationList.cs); MarkAllRead below is the no-JavaScript fallback.
    public IActionResult Index() => View("notification/Index");

    public async Task<IActionResult> MarkAllRead()
    {
        await Auth.User<User>()!.MarkNotificationsAsRead();
        return Back("/notifications");
    }
}
