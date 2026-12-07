using StarterKit.Models;

namespace StarterKit.LiveComponents;

public class NotificationList : LiveComponent
{
    public Collection<DatabaseNotification> Items { get; private set; } = new([]);

    static User CurrentUser => Auth.User<User>() ?? throw new AuthorizationException();

    public override async Task Rendering() => Items = await CurrentUser.Notifications().Get();

    public async Task MarkAllRead()
    {
        await CurrentUser.MarkNotificationsAsRead();
    }

    [On("notification-received")]
    public void Refresh() { }
}
