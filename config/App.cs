namespace StarterKit.Configuration;

public class AppConfig : ConfigFile
{
    public override object Values() => new
    {
        name = Env("APP_NAME", "StarterKit"),
        url = Env("APP_URL", "http://localhost:5000"),
        env = Env("APP_ENV", "local"),
        key = Env("APP_KEY"),
        debug = Env("APP_DEBUG", IsDevelopment || IsEnvironment("Testing")),
        locale = "en",
        fallback_locale = "en",
        timezone = "UTC",
    };
}
