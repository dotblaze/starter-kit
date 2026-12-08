using DotBlaze.Notifications;
using StarterKit.Models;
using PanelNotification = DotBlaze.Notifications.Notification;

namespace StarterKit.Panel.Pages;

/// <summary>A button on the Reports page: stores a database notification (the bell) and shows a toast.</summary>
public sealed class SendReportNotification : LiveComponent
{
    public override string View => "panel.send-notification";

    public async Task Send()
    {
        var user = Auth.User<User>() ?? throw new AuthorizationException();
        if (!StarterKit.Navigation.Menus.CanAccess("panel.admin.index", user)) throw new AuthorizationException();
        await PanelNotification.Make().Title("Your report is ready").Body("The weekly writing report was generated.").Success()
            .Actions(NotificationAction.Make("view").Label("View posts").Url("/admin/posts").MarkAsRead())
            .SendToDatabase(user);
        // A toast right away from a live component: dispatch it (Send() would show it on the next page).
        Dispatch(PanelNotification.BrowserEvent, PanelNotification.Make().Title("Report sent").Body("Check the bell in the topbar.").Info().ToArray());
        Dispatch("panel-database-notifications-sent");
    }
}
