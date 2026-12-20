using Microsoft.AspNetCore.Mvc;
using StarterKit.Models;

namespace StarterKit.Controllers;

public class NotificationController : BaseController
{
    // Fallback for the live notification list when JavaScript is disabled.
    public async Task<IActionResult> MarkAllRead()
    {
        await Auth.User<User>()!.MarkNotificationsAsRead();
        return Back("/notifications");
    }
}
