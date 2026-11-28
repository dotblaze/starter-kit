using System.Net;
using System.Text.Json;
using DotBlaze;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Tests;

[Collection("app")]
public class BroadcastingTest(StarterApp app) : IClassFixture<StarterApp>
{
    async Task<(HttpClient Browser, User User, string Cookie)> Login(Role role)
    {
        var user = await app.Run(() => User.Factory().State(u => u.Role = role).Create());
        var browser = app.Browser();
        using var response = await browser.Submit("/login", "/login", new() { ["Email"] = user.Email, ["Password"] = "password" });
        Assert.Equal("/dashboard", response.Headers.Location?.OriginalString);
        var cookie = string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
        return (browser, user, cookie);
    }

    async Task<HubConnection> Connect(string cookie = "")
    {
        var hub = new HubConnectionBuilder().WithUrl(new Uri(app.Server.BaseAddress, "/broadcasting"), options =>
        {
            options.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
            options.Transports = HttpTransportType.LongPolling;
            if (cookie.Length > 0) options.Headers["Cookie"] = cookie;
        }).Build();
        await hub.StartAsync();
        return hub;
    }

    [Fact]
    public async Task Notify_reaches_only_target_and_internal_group_cannot_be_joined()
    {
        var (admin, _, adminCookie) = await Login(Role.Admin);
        var (targetBrowser, target, cookie) = await Login(Role.User);
        using (admin)
        using (targetBrowser)
        {
            await using var recipient = await Connect(cookie);
            await using var other = await Connect(adminCookie);
            await using var guest = await Connect();
            var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            var leaked = new System.Collections.Concurrent.ConcurrentQueue<JsonElement>();
            recipient.On<JsonElement>("notification", n => received.TrySetResult(n));
            other.On<JsonElement>("notification", leaked.Enqueue);
            guest.On<JsonElement>("notification", leaked.Enqueue);
            var barriers = new List<Task>();
            foreach (var listener in new[] { other, guest })
            {
                await Assert.ThrowsAsync<HubException>(() => listener.InvokeAsync("Subscribe", $"notification:User.{target.Id}"));
                await listener.InvokeAsync("Subscribe", "notification-test-barrier");
                var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                listener.On<JsonElement>("broadcast", _ => barrier.TrySetResult());
                barriers.Add(barrier.Task);
            }
            using var response = await admin.Submit("/users", $"/users/{target.Id}/notify", []);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var notification = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("SampleNotification", notification.GetProperty("type").GetString());
            Assert.Equal("Hello! This is a test broadcast from your admin.", notification.GetProperty("data").GetProperty("message").GetString());
            await app.Run(async () => await Broadcast.Send(new Barrier()));
            await Task.WhenAll(barriers).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Empty(leaked);
            var html = await targetBrowser.GetStringAsync("/dashboard");
            Assert.Contains("notification-toasts", html);
            Assert.Contains("/build/signalr.js", html);
        }
    }

    [Fact]
    public async Task Notify_requires_admin_csrf_and_existing_target_and_is_throttled()
    {
        var (userBrowser, user, _) = await Login(Role.User);
        using (userBrowser)
            Assert.Equal(HttpStatusCode.Forbidden, (await userBrowser.Submit("/settings/profile", $"/users/{user.Id}/notify", [])).StatusCode);
        var (admin, _, _) = await Login(Role.Admin);
        using (admin)
        {
            var url = $"/users/{user.Id}/notify";
            Assert.Equal(419, (int)(await admin.PostAsync(url, new FormUrlEncodedContent([]))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Submit("/users", "/users/999999/notify", [])).StatusCode);
            admin.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            using var response = await admin.Submit("/users", url, []);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            for (var i = 0; i < 10; i++) await admin.Submit("/users", url, []);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await admin.Submit("/users", url, [])).StatusCode);
        }
        using var guest = app.Browser();
        Assert.DoesNotContain("/build/signalr.js", await guest.GetStringAsync("/login"));
    }

    [Fact]
    public async Task Database_job_waits_for_worker_then_broadcasts_and_skips_deleted_recipients()
    {
        var (browser, user, cookie) = await Login(Role.User);
        using (browser)
        {
            await using var recipient = await Connect(cookie);
            var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            recipient.On<JsonElement>("notification", n => received.TrySetResult(n));
            await app.Run(async () => await new StarterKit.Jobs.SendSampleNotification { UserId = user.Id }
                .Dispatch().OnConnection("database").OnQueue("notification-test"));
            await app.AssertDatabaseHas("jobs", new { Queue = "notification-test" });
            Assert.False(received.Task.IsCompleted);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var worker = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Worker>(app.Services);
            await worker.Run(["notification-test"], "database", TimeSpan.Zero, timeout.Token, stopWhenEmpty: true);
            Assert.Equal("SampleNotification", (await received.Task.WaitAsync(timeout.Token)).GetProperty("type").GetString());
            await app.AssertDatabaseMissing("jobs", new { Queue = "notification-test" });
            await app.Run(async () =>
            {
                await new StarterKit.Jobs.SendSampleNotification { UserId = user.Id }.Dispatch().OnConnection("database").OnQueue("notification-test");
                await (await User.FindOrFail(user.Id)).DeleteAccount();
            });
            await worker.Run(["notification-test"], "database", TimeSpan.Zero, timeout.Token, stopWhenEmpty: true);
            await app.AssertDatabaseMissing("jobs", new { Queue = "notification-test" });
            await app.AssertDatabaseMissing("failed_jobs", new { Queue = "notification-test" });
        }
    }

    public sealed record Barrier : IShouldBroadcastNow
    {
        public IEnumerable<Channel> BroadcastOn() => [new Channel("notification-test-barrier")];
    }
}
