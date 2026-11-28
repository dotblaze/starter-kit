using StarterKit.Models;
using StarterKit.Notifications;

namespace StarterKit.Jobs;

public class SendSampleNotification : Job, IShouldQueue
{
    public long UserId { get; set; }

    public override async Task Handle()
    {
        // The recipient may have been deleted while the job was waiting.
        if (await User.Find(UserId) is { } user)
            await user.Notify(new SampleNotification());
    }
}
