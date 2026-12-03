namespace ShopSphere.BuildingBlocks;

// Filled from the "RabbitMqSettings" section of appsettings.json.
public class RabbitMqSettings
{
    public const string SectionName = "RabbitMqSettings";

    public string HostName { get; set; } = "localhost";

    // 5672 = the port for programs (AMQP). 15672 is only the web dashboard.
    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";
}
