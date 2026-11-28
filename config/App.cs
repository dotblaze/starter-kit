namespace StarterKit.Configuration;

public class AppConfig : ConfigFile
{
    public override object Values() => new
    {
        name = Env("APP_NAME", "StarterKit"),
        url = Env("APP_URL"),
        key = Env("APP_KEY"),
        debug = Env("APP_DEBUG", true),
        locale = "en",
        fallback_locale = "en",
        timezone = "UTC",
    };
}
