using YawGLAPI;

namespace GTSportPlugin
{
    public struct Config
    {
        [Info(Description = "UDP port the game sends telemetry to")]
        public int Port = UDPListener.DefaultBindPort;

        [Info(Description = "Where to send the heartbeat. 255.255.255.255 broadcasts to a PlayStation on the LAN; otherwise enter the console's IP address", Name = "Game IP Address", RegexValidator = ConfigValidator.IPValidator)]
        public string IP = "255.255.255.255";

        public Config()
        {
        }
    }
}
