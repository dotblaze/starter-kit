namespace StarterKit.Notifications;

public class SampleNotification : Notification
{
    public override string[] Via(object notifiable) => ["broadcast"];

    public override object ToBroadcast(object notifiable) => new
    {
        title = "Sample notification",
        message = "Hello! This is a test broadcast from your admin.",
    };
}
