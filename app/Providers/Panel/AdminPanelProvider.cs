using DotBlaze.Panel;
using StarterKit.Models;
using StarterKit.Navigation;
using StarterKit.Panel.Widgets;

namespace StarterKit.Providers.Panel;

public sealed class AdminPanelProvider : PanelProvider
{
    public override DotBlaze.Panel.Panel Panel(DotBlaze.Panel.Panel panel) => panel
        .Id("admin")
        .Path("admin")
        .BrandName("Starter Kit Administration")
        .Access(_ => Task.FromResult(Menus.CanAccess("panel.admin.index", Auth.User<User>())))
        .Widgets(typeof(AccountStats));
}
