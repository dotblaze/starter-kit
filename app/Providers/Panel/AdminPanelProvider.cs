using DotBlaze.Panel;
using DotBlaze.Panel.Navigation;
using DotBlaze.Support.Colors;
using DotBlaze.Widgets;
using StarterKit.Models;
using StarterKit.Panel.Widgets;

namespace StarterKit.Providers.Panel;

public sealed class AdminPanelProvider : PanelProvider
{
    public override DotBlaze.Panel.Panel Panel(DotBlaze.Panel.Panel panel) => panel
        .Id("admin")
        .Path("admin")
        .BrandName("Starter Kit Administration")
        .Colors(new { primary = Color.Indigo, gray = Color.Zinc })
        .Access(_ => Task.FromResult(StarterKit.Navigation.Menus.CanAccess("panel.admin.index", Auth.User<User>())))
        .DiscoverResources(typeof(AdminPanelProvider).Assembly, "StarterKit.Panel.Resources")
        .DiscoverPages(typeof(AdminPanelProvider).Assembly, "StarterKit.Panel.Pages")
        .Widgets(typeof(AccountWidget), typeof(PanelInfoWidget), typeof(AccountStats), typeof(PostStats), typeof(PostsChart), typeof(PostCoversChart), typeof(LatestPosts))
        .NavigationGroups(NavigationGroup.Make("Insights"), NavigationGroup.Make("Help").Collapsed())
        .NavigationItems(
            NavigationItem.Make("Notifications").Url("/notifications").Icon("heroicon-o-envelope").Group("Help").Sort(1),
            NavigationItem.Make("Back to the site").Url("/").Icon("heroicon-o-arrow-uturn-left").Group("Help").Sort(2))
        .UserMenuItems(MenuItem.Make().Label("Settings").Icon("heroicon-m-cog-6-tooth").Url("/settings/profile"))
        .Profile("/settings/profile")
        .SidebarCollapsibleOnDesktop()
        .DatabaseNotifications()
        .DatabaseNotificationsPolling("30s")
        .BroadcastNotifications();
}
