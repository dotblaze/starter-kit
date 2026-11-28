namespace StarterKit.Configuration;

public class SessionConfig : ConfigFile
{
    public override object Values() => new { 
        driver = Env("SESSION_DRIVER", "cookie"),  // cookie, memory, redis, database
        connection = "", // Empty: default database / Redis connection.
        table = "sessions",
        lifetime = 120, 
        cookie = ".dotblaze.session" 
    };
}
